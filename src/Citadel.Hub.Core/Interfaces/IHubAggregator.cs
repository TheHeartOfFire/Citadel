using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Aggregates standard Citadel projections across all enabled modules that advertise
/// the corresponding capability, degrading gracefully if individual modules fail.
/// </summary>
public interface IHubAggregator
{
    /// <summary>
    /// Aggregates calendar events across enabled <c>Calendar</c>-capable modules within the given UTC window.
    /// </summary>
    Task<AggregatedResult<CalendarEventDto>> GetCalendarEventsAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? correlationId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aggregates tasks across enabled <c>Tasks</c>-capable modules.
    /// </summary>
    Task<AggregatedResult<CompiledTaskDto>> GetTasksAsync(
        string? correlationId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aggregates metric cards across enabled <c>Metrics</c>-capable modules.
    /// </summary>
    Task<AggregatedResult<MetricCardDto>> GetMetricsAsync(
        string? correlationId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Toggles completion state for a task on its owning enabled module.
    /// </summary>
    Task<CompiledTaskDto?> ToggleTaskAsync(
        string moduleId,
        string taskId,
        string? correlationId = null,
        CancellationToken cancellationToken = default);
}
