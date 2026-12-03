using Citadel.Modules.Planner.Domain;

namespace Citadel.Modules.Planner.Services;

/// <summary>
/// Summarized historical completion and RPG skill progression for North Star, AI, or export consumers.
/// </summary>
public sealed record PlannerHistorySummary(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int CompletedCount,
    int TotalXp,
    IReadOnlyList<SkillProgress> Skills,
    IReadOnlyList<PlannerTask> CompletedTasks);
