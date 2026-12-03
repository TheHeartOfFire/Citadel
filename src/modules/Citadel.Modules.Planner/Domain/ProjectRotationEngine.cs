namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Selects which concurrent project should hold focus based on anti-burnout rotation
/// and approaching hard-deadline overrides.
/// </summary>
public static class ProjectRotationEngine
{
    /// <summary>
    /// Selects the active project at <paramref name="nowUtc"/>, allowing projects inside their
    /// deadline lead window to elbow their way to the top.
    /// </summary>
    public static ProjectFocusDecision SelectFocus(IEnumerable<ProjectTrack> projects, DateTimeOffset nowUtc)
    {
        var active = projects.Where(p => !p.IsCompleted).ToArray();
        if (active.Length == 0)
        {
            return new ProjectFocusDecision(null, false, []);
        }

        var urgent = active
            .Where(p => p.HardDeadlineUtc.HasValue && nowUtc >= p.HardDeadlineUtc.Value.AddDays(-Math.Max(0, p.DeadlineLeadDays)))
            .OrderBy(p => p.HardDeadlineUtc)
            .ThenBy(p => p.RotationOrder)
            .ToArray();

        if (urgent.Length > 0)
        {
            var rest = active.Except(urgent)
                .OrderBy(p => p.LastFocusedUtc ?? DateTimeOffset.MinValue)
                .ThenBy(p => p.RotationOrder);
            var ranked = urgent.Concat(rest).ToArray();
            return new ProjectFocusDecision(ranked[0], IsDeadlineOverride: true, ranked);
        }

        var rotated = active
            .OrderBy(p => p.LastFocusedUtc ?? DateTimeOffset.MinValue)
            .ThenBy(p => p.RotationOrder)
            .ToArray();

        return new ProjectFocusDecision(rotated[0], IsDeadlineOverride: false, rotated);
    }
}
