namespace Citadel.Hub.Core.Models;

/// <summary>
/// Represents the outcome of publishing a <see cref="Citadel.Contracts.Models.CitadelEventEnvelope"/>
/// across eligible subscribing Citadel modules.
/// </summary>
/// <param name="EventId">Unique identifier of the published event.</param>
/// <param name="WasDuplicate"><c>true</c> if the event ID was already processed and therefore skipped.</param>
/// <param name="DeliveredCount">Number of modules that accepted the event.</param>
/// <param name="Failures">Per-module failures encountered during delivery.</param>
public sealed record EventRouteResult(
    Guid EventId,
    bool WasDuplicate,
    int DeliveredCount,
    IReadOnlyList<ModuleFailure> Failures);
