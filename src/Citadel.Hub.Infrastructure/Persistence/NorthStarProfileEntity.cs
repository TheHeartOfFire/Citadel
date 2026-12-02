namespace Citadel.Hub.Infrastructure.Persistence;

/// <summary>
/// EF Core persistence entity representing a saved <see cref="Citadel.Hub.Core.Models.NorthStarProfile"/>.
/// </summary>
public sealed class NorthStarProfileEntity
{
    /// <summary>Primary key matching <see cref="Citadel.Hub.Core.Models.NorthStarProfile.Id"/>.</summary>
    public Guid Id { get; set; }

    /// <summary>Profile display name.</summary>
    public string DisplayName { get; set; } = "Default";

    /// <summary>Optional personal mission statement.</summary>
    public string? MissionStatement { get; set; }

    /// <summary>JSON-serialized list of core values.</summary>
    public string CoreValuesJson { get; set; } = "[]";

    /// <summary>JSON-serialized list of long-term goals.</summary>
    public string LongTermGoalsJson { get; set; } = "[]";

    /// <summary>JSON-serialized list of weekly intentions.</summary>
    public string WeeklyIntentionsJson { get; set; } = "[]";

    /// <summary>Optional daily focus text.</summary>
    public string? DailyFocus { get; set; }

    /// <summary>UTC timestamp of last update.</summary>
    public DateTimeOffset UpdatedUtc { get; set; }
}
