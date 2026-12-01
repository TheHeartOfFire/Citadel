namespace Citadel.Hub.Core.Models;

/// <summary>
/// Represents the user's personal North Star profile: core values, long-term goals,
/// weekly intentions, and current daily focus.
/// </summary>
/// <param name="Id">Unique identifier for the profile.</param>
/// <param name="DisplayName">User-facing profile name.</param>
/// <param name="MissionStatement">Optional personal mission or guiding statement.</param>
/// <param name="CoreValues">Ordered list of personal core values.</param>
/// <param name="LongTermGoals">Ordered list of long-term goals.</param>
/// <param name="WeeklyIntentions">Ordered list of intentions for the current week.</param>
/// <param name="DailyFocus">Optional single focus statement for today.</param>
/// <param name="UpdatedUtc">UTC timestamp when the profile was last modified.</param>
public sealed record NorthStarProfile(
    Guid Id,
    string DisplayName,
    string? MissionStatement,
    IReadOnlyList<string> CoreValues,
    IReadOnlyList<string> LongTermGoals,
    IReadOnlyList<string> WeeklyIntentions,
    string? DailyFocus,
    DateTimeOffset UpdatedUtc)
{
    /// <summary>
    /// Creates a clean default <see cref="NorthStarProfile"/> for first-run initialization.
    /// </summary>
    /// <param name="displayName">Optional profile display name (defaults to <c>Default</c>).</param>
    /// <param name="utcNow">Optional timestamp override for deterministic creation.</param>
    /// <returns>A newly initialized <see cref="NorthStarProfile"/>.</returns>
    public static NorthStarProfile CreateDefault(string displayName = "Default", DateTimeOffset? utcNow = null) =>
        new(
            Id: Guid.NewGuid(),
            DisplayName: string.IsNullOrWhiteSpace(displayName) ? "Default" : displayName.Trim(),
            MissionStatement: null,
            CoreValues: [],
            LongTermGoals: [],
            WeeklyIntentions: [],
            DailyFocus: null,
            UpdatedUtc: utcNow ?? DateTimeOffset.UtcNow);

    /// <summary>
    /// Returns a copy of this profile with an updated normalized <see cref="DailyFocus"/>.
    /// </summary>
    /// <param name="focus">The new daily focus text, or blank/null to clear it.</param>
    /// <param name="utcNow">Timestamp of the update.</param>
    /// <returns>A new <see cref="NorthStarProfile"/> instance.</returns>
    public NorthStarProfile WithDailyFocus(string? focus, DateTimeOffset utcNow) =>
        this with
        {
            DailyFocus = string.IsNullOrWhiteSpace(focus) ? null : focus.Trim(),
            UpdatedUtc = utcNow
        };

    /// <summary>
    /// Returns a copy of this profile with normalized <see cref="WeeklyIntentions"/>.
    /// </summary>
    /// <param name="intentions">New weekly intentions.</param>
    /// <param name="utcNow">Timestamp of the update.</param>
    /// <returns>A new <see cref="NorthStarProfile"/> instance.</returns>
    public NorthStarProfile WithWeeklyIntentions(IEnumerable<string> intentions, DateTimeOffset utcNow) =>
        this with
        {
            WeeklyIntentions = NormalizeList(intentions),
            UpdatedUtc = utcNow
        };

    /// <summary>
    /// Returns a copy of this profile with normalized <see cref="CoreValues"/>.
    /// </summary>
    /// <param name="values">New core values.</param>
    /// <param name="utcNow">Timestamp of the update.</param>
    /// <returns>A new <see cref="NorthStarProfile"/> instance.</returns>
    public NorthStarProfile WithCoreValues(IEnumerable<string> values, DateTimeOffset utcNow) =>
        this with
        {
            CoreValues = NormalizeList(values),
            UpdatedUtc = utcNow
        };

    /// <summary>
    /// Returns a copy of this profile with normalized <see cref="LongTermGoals"/>.
    /// </summary>
    /// <param name="goals">New long-term goals.</param>
    /// <param name="utcNow">Timestamp of the update.</param>
    /// <returns>A new <see cref="NorthStarProfile"/> instance.</returns>
    public NorthStarProfile WithLongTermGoals(IEnumerable<string> goals, DateTimeOffset utcNow) =>
        this with
        {
            LongTermGoals = NormalizeList(goals),
            UpdatedUtc = utcNow
        };

    private static IReadOnlyList<string> NormalizeList(IEnumerable<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item))
            {
                continue;
            }

            var trimmed = item.Trim();
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}
