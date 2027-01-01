namespace Citadel.Modules.Planner.Data;

/// <summary>
/// Persists handled cross-module event IDs to guarantee idempotent processing.
/// </summary>
public sealed class ProcessedEventEntity
{
    /// <summary>Globally unique <c>CitadelEventEnvelope.EventId</c>.</summary>
    public Guid EventId { get; set; }

    /// <summary>Event type name.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>UTC timestamp when the event was processed.</summary>
    public DateTimeOffset ProcessedUtc { get; set; }
}
