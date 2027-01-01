namespace Citadel.Modules.ProjectMgmt.Domain;

/// <summary>
/// Represents a tracked project container in <c>Citadel.Modules.ProjectMgmt</c>.
/// </summary>
public sealed record ProjectItem(
    string Id,
    string Name,
    string? Description = null,
    bool IsActive = true,
    bool IsCompleted = false);
