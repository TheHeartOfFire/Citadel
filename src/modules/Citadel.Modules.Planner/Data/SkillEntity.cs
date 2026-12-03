namespace Citadel.Modules.Planner.Data;

/// <summary>EF Core entity for <see cref="Domain.SkillProgress"/>.</summary>
public sealed class SkillEntity
{
    /// <summary>Skill name primary key.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Cumulative XP earned.</summary>
    public int TotalXp { get; set; }
}
