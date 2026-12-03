namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Represents a concurrent long-term project participating in anti-burnout focus rotation.
/// </summary>
public sealed record ProjectTrack(
    string Id,
    string Name,
    int RotationOrder,
    DateTimeOffset? LastFocusedUtc = null,
    DateTimeOffset? HardDeadlineUtc = null,
    int DeadlineLeadDays = 14,
    bool IsCompleted = false);
