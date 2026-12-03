namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Represents a daily recurring habit with automatic consecutive-day streak tracking.
/// </summary>
public sealed record Habit(
    string Id,
    string Title,
    string? SkillName = null,
    int CurrentStreak = 0,
    int BestStreak = 0,
    DateOnly? LastCompletedDate = null)
{
    /// <summary>
    /// Records a check-in on <paramref name="date"/>, updating <see cref="CurrentStreak"/> and <see cref="BestStreak"/>.
    /// </summary>
    public Habit RecordCheckIn(DateOnly date)
    {
        if (LastCompletedDate == date)
        {
            return this;
        }

        var nextStreak = LastCompletedDate == date.AddDays(-1) ? CurrentStreak + 1 : 1;
        return this with
        {
            CurrentStreak = nextStreak,
            BestStreak = Math.Max(BestStreak, nextStreak),
            LastCompletedDate = date
        };
    }
}
