namespace Citadel.Modules.Planner.Data;

/// <summary>EF Core entity for <see cref="Domain.ProjectTrack"/>.</summary>
public sealed class ProjectTrackEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Project display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Rotation order index.</summary>
    public int RotationOrder { get; set; }

    /// <summary>UTC timestamp when the project last held focus.</summary>
    public DateTimeOffset? LastFocusedUtc { get; set; }

    /// <summary>Optional hard deadline in UTC.</summary>
    public DateTimeOffset? HardDeadlineUtc { get; set; }

    /// <summary>Days before <see cref="HardDeadlineUtc"/> when deadline override activates.</summary>
    public int DeadlineLeadDays { get; set; } = 14;

    /// <summary>Whether the project is completed.</summary>
    public bool IsCompleted { get; set; }
}
