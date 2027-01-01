using Citadel.Contracts.Enums;
using Citadel.Modules.ProjectMgmt.Domain;

namespace Citadel.Modules.ProjectMgmt.Data;

/// <summary>EF Core entity for <see cref="ProjectTask"/>.</summary>
public sealed class ProjectTaskEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Owning phase ID.</summary>
    public string PhaseId { get; set; } = string.Empty;

    /// <summary>Task title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Completion state.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>Sequential or Async execution mode.</summary>
    public ProjectExecutionMode ExecutionMode { get; set; } = ProjectExecutionMode.Sequential;

    /// <summary>Order index within the phase.</summary>
    public int OrderIndex { get; set; }

    /// <summary>Priority level.</summary>
    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    /// <summary>Optional RPG skill name.</summary>
    public string? SkillName { get; set; }

    /// <summary>JSON-serialized tags.</summary>
    public string TagsJson { get; set; } = "[]";
}
