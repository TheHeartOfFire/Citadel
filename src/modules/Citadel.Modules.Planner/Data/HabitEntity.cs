namespace Citadel.Modules.Planner.Data;

/// <summary>EF Core entity for <see cref="Domain.Habit"/>.</summary>
public sealed class HabitEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Habit title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional RPG skill name.</summary>
    public string? SkillName { get; set; }

    /// <summary>Current consecutive-day streak.</summary>
    public int CurrentStreak { get; set; }

    /// <summary>Best streak achieved.</summary>
    public int BestStreak { get; set; }

    /// <summary>Last check-in date.</summary>
    public DateOnly? LastCompletedDate { get; set; }
}
