using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Core.Services;
using FluentAssertions;

namespace Citadel.Hub.Core.Tests;

public class IngestRouterTests
{
    private static ModuleManifest Manifest(string id, params ModuleCapability[] capabilities) =>
        new(id, id, "0.1.0", "Test", $"http://localhost/{id}", capabilities);

    [Fact]
    public async Task RouteAsync_WhenTargetModuleSupportsIngest_ShouldDeliverWithCorrelationId()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("planner", ModuleCapability.Ingest));

        string? capturedCorrelationId = null;
        var client = new StubClient((m, item, cid) =>
        {
            capturedCorrelationId = cid;
            return true;
        });

        var router = new IngestRouter(registry, client);
        var result = await router.RouteAsync(new IngestItemDto("Buy groceries", "planner"), "corr-ing-1");

        result.Succeeded.Should().BeTrue();
        result.TargetModuleId.Should().Be("planner");
        result.CorrelationId.Should().Be("corr-ing-1");
        result.FailureReason.Should().BeNull();
        capturedCorrelationId.Should().Be("corr-ing-1");
    }

    [Fact]
    public async Task RouteAsync_WhenTargetModuleMissingDisabledOrLacksCapability_ShouldFailGracefully()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5101"), Manifest("budget", ModuleCapability.Metrics));
        await registry.RegisterAsync(new Uri("http://localhost:5102"), Manifest("planner", ModuleCapability.Ingest));
        await registry.SetEnabledAsync("planner", false);

        var router = new IngestRouter(registry, new StubClient((_, _, _) => true));

        var missing = await router.RouteAsync(new IngestItemDto("Note", "unknown"));
        var unsupported = await router.RouteAsync(new IngestItemDto("Note", "budget"));
        var disabled = await router.RouteAsync(new IngestItemDto("Note", "planner"));

        missing.Succeeded.Should().BeFalse();
        unsupported.Succeeded.Should().BeFalse();
        disabled.Succeeded.Should().BeFalse();
    }

    private sealed class StubClient(Func<ModuleRegistration, IngestItemDto, string, bool> onIngest) : IModuleClient
    {
        public Task<bool> SendIngestAsync(ModuleRegistration module, IngestItemDto item, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(onIngest(module, item, correlationId));

        public Task<ModuleHealthDto> GetHealthAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(ModuleRegistration module, DateTimeOffset fromUtc, DateTimeOffset toUtc, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<CompiledTaskDto?> ToggleTaskAsync(ModuleRegistration module, string taskId, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> PublishEventAsync(ModuleRegistration module, CitadelEventEnvelope envelope, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<SidebarPanelDto?> GetSidebarPanelAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> InvokeSidebarActionAsync(ModuleRegistration module, string method, string actionPath, string correlationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
