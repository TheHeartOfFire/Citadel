using Citadel.Contracts.Enums;

namespace Citadel.Modules.HoneyDo.Data;

/// <summary>
/// EF Core entity for a household chore in <c>honey-do.db</c>.
/// </summary>
public sealed class ChoreEntity
{
    /// <summary>Unique chore identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Chore title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional person who requested the chore.</summary>
    public string? RequestedBy { get; set; }

    /// <summary>Optional room or area (e.g., Kitchen, Yard).</summary>
    public string? Area { get; set; }

    /// <summary>Chore priority.</summary>
    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    /// <summary>Whether the chore qualifies as low-hanging fruit for spare bandwidth.</summary>
    public bool IsLowImpact { get; set; } = true;

    /// <summary>Optional recurrence interval in days (e.g., 1 = daily, 7 = weekly).</summary>
    public int? RecurrenceDays { get; set; }

    /// <summary>Optional due timestamp in UTC.</summary>
    public DateTimeOffset? DueUtc { get; set; }

    /// <summary>Whether the chore is completed.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>UTC completion timestamp.</summary>
    public DateTimeOffset? CompletedUtc { get; set; }

    /// <summary>RPG skill awarded on completion.</summary>
    public string SkillName { get; set; } = "Household";

    /// <summary>JSON-serialized tags.</summary>
    public string TagsJson { get; set; } = "[]";
}
