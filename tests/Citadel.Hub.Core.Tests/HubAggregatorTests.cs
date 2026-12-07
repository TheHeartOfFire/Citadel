using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Core.Services;
using FluentAssertions;

namespace Citadel.Hub.Core.Tests;

public class HubAggregatorTests
{
    private static ModuleManifest Manifest(string id, params ModuleCapability[] capabilities) =>
        new(id, id, "0.1.0", "Test", $"http://localhost/{id}", capabilities);

    [Fact]
    public async Task GetCalendarEventsAsync_ShouldAggregateAndSortByStartUtc()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5101"), Manifest("budget", ModuleCapability.Calendar));
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("planner", ModuleCapability.Calendar));
        await registry.RegisterAsync(new Uri("http://localhost:5103"), Manifest("journal", ModuleCapability.Ingest));

        var t0 = new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
        var client = new FakeModuleClient
        {
            CalendarHandler = (m, _, _, _) => m.ModuleId switch
            {
                "budget" => [new CalendarEventDto("b1", "budget", "Bill Due", t0.AddHours(3), t0.AddHours(4))],
                "planner" => [new CalendarEventDto("p1", "planner", "Deep Work", t0, t0.AddHours(2))],
                _ => []
            }
        };

        var aggregator = new HubAggregator(registry, client);
        var result = await aggregator.GetCalendarEventsAsync(t0.AddHours(-1), t0.AddHours(10), "corr-cal");

        result.CorrelationId.Should().Be("corr-cal");
        result.Failures.Should().BeEmpty();
        result.Items.Select(e => e.Id).Should().Equal("p1", "b1");
    }

    [Fact]
    public async Task GetTasksAsync_ShouldSortIncompleteHighPriorityFirst()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("planner", ModuleCapability.Tasks));

        var dueSoon = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        var client = new FakeModuleClient
        {
            TasksHandler = (_, _) =>
            [
                new CompiledTaskDto("t-done", "planner", "Done", true, TaskPriority.High),
                new CompiledTaskDto("t-low", "planner", "Low", false, TaskPriority.Low),
                new CompiledTaskDto("t-high-later", "planner", "High Later", false, TaskPriority.High, DueUtc: dueSoon.AddDays(1)),
                new CompiledTaskDto("t-high-soon", "planner", "High Soon", false, TaskPriority.High, DueUtc: dueSoon)
            ]
        };

        var aggregator = new HubAggregator(registry, client);
        var result = await aggregator.GetTasksAsync("corr-tasks");

        result.Items.Select(t => t.Id).Should().Equal("t-high-soon", "t-high-later", "t-low", "t-done");
    }

    [Fact]
    public async Task GetMetricsAsync_WhenOneModuleFails_ShouldDegradeGracefully()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5101"), Manifest("budget", ModuleCapability.Metrics));
        await registry.RegisterAsync(new Uri("http://localhost:5104"), Manifest("biometrics", ModuleCapability.Metrics));

        var client = new FakeModuleClient
        {
            MetricsHandler = (m, _) =>
            {
                if (m.ModuleId == "budget")
                {
                    throw new InvalidOperationException("Connection refused");
                }

                return [new MetricCardDto("hrv", "biometrics", "HRV", "68", "ms", Category: MetricCategory.Biometrics)];
            }
        };

        var aggregator = new HubAggregator(registry, client);
        var result = await aggregator.GetMetricsAsync("corr-met");

        result.Items.Should().ContainSingle(x => x.Id == "hrv");
        result.Failures.Should().ContainSingle(f => f.ModuleId == "budget" && f.Reason.Contains("Connection refused"));
    }

    [Fact]
    public async Task ToggleTaskAsync_ShouldRouteToEnabledOwningModule()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("planner", ModuleCapability.Tasks));

        var client = new FakeModuleClient
        {
            ToggleHandler = (m, taskId, _) =>
                new CompiledTaskDto(taskId, m.ModuleId, "Toggled", IsCompleted: true)
        };

        var aggregator = new HubAggregator(registry, client);
        var toggled = await aggregator.ToggleTaskAsync("planner", "tsk-1", "corr-tog");
        var missing = await aggregator.ToggleTaskAsync("unknown", "tsk-1", "corr-tog");

        toggled.Should().NotBeNull();
        toggled!.IsCompleted.Should().BeTrue();
        missing.Should().BeNull();
    }

    private sealed class FakeModuleClient : IModuleClient
    {
        public Func<ModuleRegistration, DateTimeOffset, DateTimeOffset, string, IReadOnlyList<CalendarEventDto>>? CalendarHandler { get; init; }
        public Func<ModuleRegistration, string, IReadOnlyList<CompiledTaskDto>>? TasksHandler { get; init; }
        public Func<ModuleRegistration, string, string, CompiledTaskDto?>? ToggleHandler { get; init; }
        public Func<ModuleRegistration, string, IReadOnlyList<MetricCardDto>>? MetricsHandler { get; init; }

        public Task<ModuleHealthDto> GetHealthAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModuleHealthDto(module.ModuleId, "Healthy", DateTimeOffset.UtcNow));

        public Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(ModuleRegistration module, DateTimeOffset fromUtc, DateTimeOffset toUtc, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(CalendarHandler?.Invoke(module, fromUtc, toUtc, correlationId) ?? []);

        public Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(TasksHandler?.Invoke(module, correlationId) ?? []);

        public Task<CompiledTaskDto?> ToggleTaskAsync(ModuleRegistration module, string taskId, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ToggleHandler?.Invoke(module, taskId, correlationId));

        public Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(MetricsHandler?.Invoke(module, correlationId) ?? []);

        public Task<bool> SendIngestAsync(ModuleRegistration module, IngestItemDto item, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> PublishEventAsync(ModuleRegistration module, CitadelEventEnvelope envelope, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<SidebarPanelDto?> GetSidebarPanelAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SidebarPanelDto?>(null);

        public Task<bool> InvokeSidebarActionAsync(ModuleRegistration module, string method, string actionPath, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
