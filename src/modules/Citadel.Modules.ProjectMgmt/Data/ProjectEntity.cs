namespace Citadel.Modules.ProjectMgmt.Data;

/// <summary>EF Core entity for <see cref="Domain.ProjectItem"/>.</summary>
public sealed class ProjectEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Project name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description.</summary>
    public string? Description { get; set; }

    /// <summary>Whether this project is currently active.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Whether this project is completed.</summary>
    public bool IsCompleted { get; set; }
}
