using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Transport abstraction used by <see cref="Citadel.Hub.Core"/> services to communicate
/// with registered Citadel modules without coupling Core to HTTP client details.
/// </summary>
public interface IModuleClient
{
    /// <summary>Queries <c>GET /citadel/health</c> on the target module.</summary>
    Task<ModuleHealthDto> GetHealthAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Queries <c>GET /citadel/calendar</c> on the target module.</summary>
    Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(
        ModuleRegistration module,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Queries <c>GET /citadel/tasks</c> on the target module.</summary>
    Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Calls <c>POST /citadel/tasks/{taskId}/toggle</c> on the target module.</summary>
    Task<CompiledTaskDto?> ToggleTaskAsync(
        ModuleRegistration module,
        string taskId,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Queries <c>GET /citadel/metrics</c> on the target module.</summary>
    Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Sends an <see cref="IngestItemDto"/> to <c>POST /citadel/ingest</c> on the target module.</summary>
    Task<bool> SendIngestAsync(
        ModuleRegistration module,
        IngestItemDto item,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Delivers a <see cref="CitadelEventEnvelope"/> to <c>POST /citadel/events</c> on the target module.</summary>
    Task<bool> PublishEventAsync(
        ModuleRegistration module,
        CitadelEventEnvelope envelope,
        CancellationToken cancellationToken = default);

    /// <summary>Queries <c>GET /citadel/sidebar/ui</c> for native declarative sidebar widgets, or <c>null</c> if unsupported.</summary>
    Task<SidebarPanelDto?> GetSidebarPanelAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Invokes an action endpoint declared by a <see cref="SidebarWidgetDto"/>.</summary>
    Task<bool> InvokeSidebarActionAsync(
        ModuleRegistration module,
        string method,
        string actionPath,
        string correlationId,
        CancellationToken cancellationToken = default);
}
