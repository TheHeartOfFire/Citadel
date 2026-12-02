namespace Citadel.Hub.Core.Models;

/// <summary>
/// Represents the combined output of querying multiple Citadel modules for a single projection,
/// preserving partial results when individual modules are offline or degraded.
/// </summary>
/// <typeparam name="T">Projection item type.</typeparam>
/// <param name="Items">Successfully collected and ordered items.</param>
/// <param name="Failures">Per-module failures encountered during aggregation.</param>
/// <param name="CorrelationId">Correlation ID used across all module requests in this operation.</param>
public sealed record AggregatedResult<T>(
    IReadOnlyList<T> Items,
    IReadOnlyList<ModuleFailure> Failures,
    string CorrelationId);
