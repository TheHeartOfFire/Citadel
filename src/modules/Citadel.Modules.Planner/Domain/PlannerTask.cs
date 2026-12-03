using Citadel.Contracts.Enums;

namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Core task item in <c>Citadel.Modules.Planner</c>, supporting unscheduled completion,
/// backdating, radar lead windows, and sequential dependencies.
/// </summary>
public sealed record PlannerTask(
    string Id,
    string Title,
    bool IsCompleted,
    TaskPriority Priority = TaskPriority.Normal,
    IntentionScope Scope = IntentionScope.None,
    TaskImpact Impact = TaskImpact.Focused,
    string? SkillName = null,
    DateTimeOffset? DueUtc = null,
    int RadarLeadDays = 0,
    DateTimeOffset? ScheduledStartUtc = null,
    DateTimeOffset? ScheduledEndUtc = null,
    DateTimeOffset? CompletedUtc = null,
    string? BlockedByTaskId = null,
    IReadOnlyList<string>? Tags = null);
