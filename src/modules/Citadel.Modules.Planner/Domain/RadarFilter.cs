namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Filters <see cref="PlannerTask"/> items to surface only unblocked, on-radar tasks
/// and low-hanging fruit for spare bandwidth windows.
/// </summary>
public static class RadarFilter
{
    /// <summary>
    /// Returns incomplete tasks that are unblocked and within their radar lead window at <paramref name="nowUtc"/>.
    /// </summary>
    public static IReadOnlyList<PlannerTask> GetActiveRadar(IEnumerable<PlannerTask> tasks, DateTimeOffset nowUtc)
    {
        var all = tasks.ToArray();
        var completedIds = all
            .Where(t => t.IsCompleted)
            .Select(t => t.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return all
            .Where(t => !t.IsCompleted)
            .Where(t => string.IsNullOrWhiteSpace(t.BlockedByTaskId) || completedIds.Contains(t.BlockedByTaskId))
            .Where(t => !t.DueUtc.HasValue || t.RadarLeadDays <= 0 || nowUtc >= t.DueUtc.Value.AddDays(-t.RadarLeadDays))
            .ToArray();
    }

    /// <summary>
    /// Returns on-radar <see cref="TaskImpact.LowImpact"/> tasks suitable for spare bandwidth.
    /// </summary>
    public static IReadOnlyList<PlannerTask> GetLowHangingFruit(IEnumerable<PlannerTask> tasks, DateTimeOffset nowUtc) =>
        GetActiveRadar(tasks, nowUtc)
            .Where(t => t.Impact == TaskImpact.LowImpact)
            .ToArray();
}
