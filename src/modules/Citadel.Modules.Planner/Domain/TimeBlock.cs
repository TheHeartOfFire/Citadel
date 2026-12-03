namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Represents a scheduled block on the user's timeline (elastic work block, focused chore, or leisure).
/// </summary>
public sealed record TimeBlock(
    string Id,
    string Title,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    BandwidthMode Bandwidth = BandwidthMode.Focused,
    string? LinkedTaskId = null);
