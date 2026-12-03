namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Automatically shifts rough downstream <see cref="PlannerTask.DueUtc"/> dates
/// when a blocking predecessor task finishes early or late.
/// </summary>
public static class SequentialScheduleShifter
{
    /// <summary>
    /// Returns updated <see cref="PlannerTask"/> items with downstream dependent tasks shifted
    /// by <c>completedTask.CompletedUtc - completedTask.DueUtc</c>.
    /// </summary>
    public static IReadOnlyList<PlannerTask> ShiftDownstream(
        IEnumerable<PlannerTask> allTasks,
        PlannerTask completedTask)
    {
        var list = allTasks.ToList();
        if (!completedTask.DueUtc.HasValue || !completedTask.CompletedUtc.HasValue)
        {
            return list;
        }

        var delta = completedTask.CompletedUtc.Value - completedTask.DueUtc.Value;
        if (delta == TimeSpan.Zero)
        {
            return list;
        }

        var downstreamIds = CollectDownstreamIds(list, completedTask.Id);
        for (var i = 0; i < list.Count; i++)
        {
            var task = list[i];
            if (!task.IsCompleted && task.DueUtc.HasValue && downstreamIds.Contains(task.Id))
            {
                list[i] = task with { DueUtc = task.DueUtc.Value + delta };
            }
        }

        return list;
    }

    private static HashSet<string> CollectDownstreamIds(IReadOnlyList<PlannerTask> tasks, string rootId)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(rootId);

        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            foreach (var child in tasks.Where(t => string.Equals(t.BlockedByTaskId, currentId, StringComparison.OrdinalIgnoreCase)))
            {
                if (result.Add(child.Id))
                {
                    queue.Enqueue(child.Id);
                }
            }
        }

        return result;
    }
}
