namespace Citadel.Contracts.Models;

/// <summary>
/// Standard envelope for cross-module domain events routed through the Citadel Hub event bus.
/// </summary>
/// <param name="EventId">Globally unique event identifier for idempotency.</param>
/// <param name="EventType">Dot- or PascalCase event name (e.g., <c>TaskCompleted</c>).</param>
/// <param name="SourceModuleId">Identifier of the module that emitted the event.</param>
/// <param name="TimestampUtc">UTC timestamp when the event was created.</param>
/// <param name="CorrelationId">Correlation ID linking this event to the originating user action.</param>
/// <param name="PayloadJson">Optional JSON-serialized event payload.</param>
public sealed record CitadelEventEnvelope(
    Guid EventId,
    string EventType,
    string SourceModuleId,
    DateTimeOffset TimestampUtc,
    string CorrelationId,
    string? PayloadJson = null);
