using Citadel.Contracts.Enums;

namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Computes RPG XP rewards for completed tasks and habits.
/// </summary>
public static class XpCalculator
{
    /// <summary>
    /// Calculates XP awarded for a task based on <paramref name="priority"/> and optional <paramref name="streakDays"/>.
    /// </summary>
    public static int CalculateTaskXp(TaskPriority priority, int streakDays = 0)
    {
        var baseXp = priority switch
        {
            TaskPriority.Low => 15,
            TaskPriority.High => 50,
            _ => 25
        };

        var bonus = Math.Clamp(streakDays * 5, 0, 50);
        return baseXp + bonus;
    }
}
