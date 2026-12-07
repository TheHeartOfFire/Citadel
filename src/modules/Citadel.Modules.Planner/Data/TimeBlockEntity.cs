using Citadel.Modules.Planner.Domain;

namespace Citadel.Modules.Planner.Data;

/// <summary>EF Core entity for <see cref="TimeBlock"/>.</summary>
public sealed class TimeBlockEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Block title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Start timestamp in UTC.</summary>
    public DateTimeOffset StartUtc { get; set; }

    /// <summary>End timestamp in UTC.</summary>
    public DateTimeOffset EndUtc { get; set; }

    /// <summary>Bandwidth mode.</summary>
    public BandwidthMode Bandwidth { get; set; } = BandwidthMode.Focused;

    /// <summary>Optional linked task ID.</summary>
    public string? LinkedTaskId { get; set; }

    /// <summary>Recurrence cadence.</summary>
    public RecurrencePattern Recurrence { get; set; } = RecurrencePattern.None;
}
