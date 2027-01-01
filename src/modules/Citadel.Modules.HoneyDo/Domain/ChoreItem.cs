using Citadel.Contracts.Enums;

namespace Citadel.Modules.HoneyDo.Domain;

/// <summary>
/// Represents a household chore or honey-do request that can sync with Planner and award RPG XP.
/// </summary>
public sealed record ChoreItem(
    string Id,
    string Title,
    string? RequestedBy,
    string? Area,
    TaskPriority Priority,
    bool IsLowImpact,
    int? RecurrenceDays,
    DateTimeOffset? DueUtc,
    bool IsCompleted,
    DateTimeOffset? CompletedUtc,
    string SkillName,
    IReadOnlyList<string> Tags);
