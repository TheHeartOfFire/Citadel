namespace Citadel.Modules.Journaling.Domain;

/// <summary>
/// Provides rotating daily reflection prompts and journaling streak calculations.
/// </summary>
public static class ReflectionPrompts
{
    private static readonly string[] Prompts =
    [
        "What moved forward today, even if it felt small?",
        "Where did your focus naturally flow, and what drained your energy?",
        "What is one thing on your mind that you can write down and let go of for tonight?",
        "Which win from today deserves a quiet pat on the back?",
        "If tomorrow only had room for one meaningful step, what would it be?",
        "What pattern or lesson showed up in your work or habits this week?",
        "What are you grateful for right now in this season?"
    ];

    /// <summary>Returns a deterministic daily prompt for <paramref name="date"/>, or all prompts.</summary>
    public static string GetPromptForDate(DateOnly date) =>
        Prompts[Math.Abs(date.DayNumber) % Prompts.Length];

    /// <summary>Returns all built-in reflection prompts.</summary>
    public static IReadOnlyList<string> GetAll() => Prompts;

    /// <summary>Computes consecutive UTC journaling days ending today or yesterday.</summary>
    public static int CalculateCurrentStreak(IEnumerable<DateTimeOffset> entryTimestampsUtc, DateOnly todayUtc)
    {
        var dates = entryTimestampsUtc
            .Select(ts => DateOnly.FromDateTime(ts.UtcDateTime))
            .ToHashSet();

        if (dates.Count == 0)
        {
            return 0;
        }

        var cursor = dates.Contains(todayUtc) ? todayUtc : todayUtc.AddDays(-1);
        if (!dates.Contains(cursor))
        {
            return 0;
        }

        var streak = 0;
        while (dates.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }
}
