namespace Citadel.Hub.Core.Models;

/// <summary>
/// Represents the outcome of routing a quick-capture item to a target Citadel module.
/// </summary>
/// <param name="Succeeded">Whether the target module accepted the ingested item.</param>
/// <param name="TargetModuleId">Identifier of the target module.</param>
/// <param name="CorrelationId">Correlation ID attached to the ingest request.</param>
/// <param name="FailureReason">Optional diagnostic reason when <see cref="Succeeded"/> is <c>false</c>.</param>
public sealed record IngestRouteResult(
    bool Succeeded,
    string TargetModuleId,
    string CorrelationId,
    string? FailureReason = null);
