using Citadel.Contracts.Enums;

namespace Citadel.Modules.ProjectMgmt.Domain;

/// <summary>
/// Represents a bite-sized task inside a <see cref="ProjectPhase"/>.
/// </summary>
public sealed record ProjectTask(
    string Id,
    string PhaseId,
    string Title,
    bool IsCompleted,
    ProjectExecutionMode ExecutionMode = ProjectExecutionMode.Sequential,
    int OrderIndex = 1,
    TaskPriority Priority = TaskPriority.Normal,
    string? SkillName = null,
    IReadOnlyList<string>? Tags = null);
