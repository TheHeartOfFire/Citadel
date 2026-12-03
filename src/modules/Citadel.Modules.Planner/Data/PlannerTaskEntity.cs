using Citadel.Contracts.Enums;
using Citadel.Modules.Planner.Domain;

namespace Citadel.Modules.Planner.Data;

/// <summary>EF Core entity for <see cref="PlannerTask"/>.</summary>
public sealed class PlannerTaskEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Task title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Whether the task is completed.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>Priority level.</summary>
    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    /// <summary>Intention horizon.</summary>
    public IntentionScope Scope { get; set; } = IntentionScope.None;

    /// <summary>Attention impact level.</summary>
    public TaskImpact Impact { get; set; } = TaskImpact.Focused;

    /// <summary>Optional RPG skill name.</summary>
    public string? SkillName { get; set; }

    /// <summary>Optional due date in UTC.</summary>
    public DateTimeOffset? DueUtc { get; set; }

    /// <summary>Days before due date when the task enters the radar.</summary>
    public int RadarLeadDays { get; set; }

    /// <summary>Optional scheduled start time in UTC.</summary>
    public DateTimeOffset? ScheduledStartUtc { get; set; }

    /// <summary>Optional scheduled end time in UTC.</summary>
    public DateTimeOffset? ScheduledEndUtc { get; set; }

    /// <summary>Actual completion timestamp (supports backdating).</summary>
    public DateTimeOffset? CompletedUtc { get; set; }

    /// <summary>Optional predecessor task ID.</summary>
    public string? BlockedByTaskId { get; set; }

    /// <summary>JSON-serialized tag list.</summary>
    public string TagsJson { get; set; } = "[]";
}
