namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Tracks RPG experience points and derived level for a personal skill category.
/// </summary>
public sealed record SkillProgress(string Name, int TotalXp)
{
    /// <summary>Current skill level derived from <see cref="TotalXp"/>.</summary>
    public int Level => 1 + (int)Math.Floor(Math.Sqrt(Math.Max(0, TotalXp) / 50.0));

    /// <summary>Returns an updated <see cref="SkillProgress"/> with <paramref name="xp"/> added.</summary>
    public SkillProgress AddXp(int xp) =>
        this with { TotalXp = Math.Max(0, TotalXp + Math.Max(0, xp)) };
}
