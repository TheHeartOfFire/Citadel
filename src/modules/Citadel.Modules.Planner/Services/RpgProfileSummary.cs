using Citadel.Contracts.Enums;

namespace Citadel.Modules.Planner.Services;

/// <summary>Detailed RPG skill progress view including XP toward the next level.</summary>
public sealed record RpgSkillView(
    string Name,
    int TotalXp,
    int Level,
    int CurrentLevelXp,
    int NextLevelXp,
    int XpToNextLevel,
    int ProgressPercent);

/// <summary>Recent completed task entry for the RPG quest log.</summary>
public sealed record RecentQuestEntry(
    string Id,
    string Title,
    string SkillName,
    TaskPriority Priority,
    int XpAwarded,
    DateTimeOffset CompletedUtc);

/// <summary>Aggregated character/RPG overview for the dedicated RPG view.</summary>
public sealed record RpgProfileSummary(
    int TotalLevel,
    int TotalXp,
    int BestStreakDays,
    IReadOnlyList<RpgSkillView> Skills,
    IReadOnlyList<RecentQuestEntry> RecentQuests);
