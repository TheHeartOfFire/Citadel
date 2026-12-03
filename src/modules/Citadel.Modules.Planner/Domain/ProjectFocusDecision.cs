namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Result of evaluating which project should currently hold focus.
/// </summary>
public sealed record ProjectFocusDecision(
    ProjectTrack? ActiveProject,
    bool IsDeadlineOverride,
    IReadOnlyList<ProjectTrack> RankedProjects);
