namespace Citadel.Modules.ProjectMgmt.Domain;

/// <summary>
/// Represents a milestone phase inside a <see cref="ProjectItem"/>.
/// </summary>
public sealed record ProjectPhase(
    string Id,
    string ProjectId,
    string Name,
    int OrderIndex,
    DateTimeOffset? TargetDateUtc = null);
