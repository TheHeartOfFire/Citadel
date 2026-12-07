using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Core.Services;
using FluentAssertions;

namespace Citadel.Hub.Core.Tests;

public class EventRouterTests
{
    private static ModuleManifest Manifest(string id, params ModuleCapability[] capabilities) =>
        new(id, id, "0.1.0", "Test", $"http://localhost/{id}", capabilities);

    [Fact]
    public async Task PublishAsync_ShouldDeliverToOtherEnabledEventModulesAndExcludeSource()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5101"), Manifest("planner", ModuleCapability.Events));
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("journal", ModuleCapability.Events));
        await registry.RegisterAsync(new Uri("http://localhost:5103"), Manifest("budget", ModuleCapability.Metrics));

        var deliveredTo = new List<string>();
        var client = new StubEventClient((m, _) =>
        {
            deliveredTo.Add(m.ModuleId);
            return true;
        });

        var router = new EventRouter(registry, client);
        var envelope = new CitadelEventEnvelope(Guid.NewGuid(), "TaskCompleted", "planner", DateTimeOffset.UtcNow, "corr-evt-1");

        var result = await router.PublishAsync(envelope);

        result.WasDuplicate.Should().BeFalse();
        result.DeliveredCount.Should().Be(1);
        result.Failures.Should().BeEmpty();
        deliveredTo.Should().Equal("journal");
    }

    [Fact]
    public async Task PublishAsync_WhenEventIdAlreadySeen_ShouldIgnoreDuplicate()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("journal", ModuleCapability.Events));

        var callCount = 0;
        var router = new EventRouter(registry, new StubEventClient((_, _) =>
        {
            callCount++;
            return true;
        }));

        var envelope = new CitadelEventEnvelope(Guid.NewGuid(), "TaskCompleted", "planner", DateTimeOffset.UtcNow, "corr-evt-2");

        var first = await router.PublishAsync(envelope);
        var duplicate = await router.PublishAsync(envelope);

        first.WasDuplicate.Should().BeFalse();
        first.DeliveredCount.Should().Be(1);
        duplicate.WasDuplicate.Should().BeTrue();
        duplicate.DeliveredCount.Should().Be(0);
        callCount.Should().Be(1);
    }

    [Fact]
    public async Task PublishAsync_WhenOneSubscriberFails_ShouldRecordFailureAndDeliverToOthers()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("journal", ModuleCapability.Events));
        await registry.RegisterAsync(new Uri("http://localhost:5103"), Manifest("biometrics", ModuleCapability.Events));

        var router = new EventRouter(registry, new StubEventClient((m, _) =>
        {
            if (m.ModuleId == "journal")
            {
                throw new InvalidOperationException("Timeout");
            }

            return true;
        }));

        var envelope = new CitadelEventEnvelope(Guid.NewGuid(), "TaskCompleted", "planner", DateTimeOffset.UtcNow, "corr-evt-3");
        var result = await router.PublishAsync(envelope);

        result.DeliveredCount.Should().Be(1);
        result.Failures.Should().ContainSingle(f => f.ModuleId == "journal" && f.Reason.Contains("Timeout"));
    }

    private sealed class StubEventClient(Func<ModuleRegistration, CitadelEventEnvelope, bool> onPublish) : IModuleClient
    {
        public Task<bool> PublishEventAsync(ModuleRegistration module, CitadelEventEnvelope envelope, CancellationToken cancellationToken = default) =>
            Task.FromResult(onPublish(module, envelope));

        public Task<ModuleHealthDto> GetHealthAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(ModuleRegistration module, DateTimeOffset fromUtc, DateTimeOffset toUtc, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<CompiledTaskDto?> ToggleTaskAsync(ModuleRegistration module, string taskId, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> SendIngestAsync(ModuleRegistration module, IngestItemDto item, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<SidebarPanelDto?> GetSidebarPanelAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> InvokeSidebarActionAsync(ModuleRegistration module, string method, string actionPath, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
