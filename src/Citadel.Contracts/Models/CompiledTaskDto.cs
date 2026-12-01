using Citadel.Contracts.Enums;

namespace Citadel.Contracts.Models;

/// <summary>
/// Represents a task or intention projected into the Hub's compiled interactive task list.
/// </summary>
/// <param name="Id">Module-scoped unique task identifier.</param>
/// <param name="ModuleId">Identifier of the owning module.</param>
/// <param name="Title">Short task description.</param>
/// <param name="IsCompleted">Whether the task is currently completed.</param>
/// <param name="Priority">Task priority level.</param>
/// <param name="IntentionScope">Associated planning horizon (Daily, Weekly, Monthly, or None).</param>
/// <param name="DueUtc">Optional due date in UTC.</param>
/// <param name="Tags">Optional list of categorization tags.</param>
public sealed record CompiledTaskDto(
    string Id,
    string ModuleId,
    string Title,
    bool IsCompleted,
    TaskPriority Priority = TaskPriority.Normal,
    IntentionScope IntentionScope = IntentionScope.None,
    DateTimeOffset? DueUtc = null,
    IReadOnlyList<string>? Tags = null);
