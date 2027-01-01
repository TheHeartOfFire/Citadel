namespace Citadel.Modules.ProjectMgmt.Data;

/// <summary>EF Core entity for <see cref="Domain.ProjectPhase"/>.</summary>
public sealed class PhaseEntity
{
    /// <summary>Primary key.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Owning project ID.</summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>Phase title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Ordering index within the project.</summary>
    public int OrderIndex { get; set; }

    /// <summary>Optional target date in UTC.</summary>
    public DateTimeOffset? TargetDateUtc { get; set; }
}
