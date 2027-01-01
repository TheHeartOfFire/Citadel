namespace Citadel.Modules.ProjectMgmt.Domain;

/// <summary>
/// Evaluates active phases, completion percentages, and unblocked sequential/async tasks.
/// </summary>
public static class PhasePipelineEngine
{
    /// <summary>
    /// Returns the first <see cref="ProjectPhase"/> (by <see cref="ProjectPhase.OrderIndex"/>)
    /// that still has incomplete tasks, or the first phase if all/none are complete.
    /// </summary>
    public static ProjectPhase? GetActivePhase(
        IEnumerable<ProjectPhase> phases,
        IEnumerable<ProjectTask> tasks)
    {
        var ordered = phases.OrderBy(p => p.OrderIndex).ToArray();
        if (ordered.Length == 0)
        {
            return null;
        }

        var taskList = tasks.ToArray();
        foreach (var phase in ordered)
        {
            var phaseTasks = taskList.Where(t => t.PhaseId == phase.Id).ToArray();
            if (phaseTasks.Length == 0 || phaseTasks.Any(t => !t.IsCompleted))
            {
                return phase;
            }
        }

        return ordered[^1];
    }

    /// <summary>
    /// Returns the completion percentage (0–100) for <paramref name="phaseId"/>.
    /// </summary>
    public static int GetPhaseProgressPercent(string phaseId, IEnumerable<ProjectTask> tasks)
    {
        var phaseTasks = tasks.Where(t => t.PhaseId == phaseId).ToArray();
        if (phaseTasks.Length == 0)
        {
            return 0;
        }

        var done = phaseTasks.Count(t => t.IsCompleted);
        return (int)Math.Round((done / (double)phaseTasks.Length) * 100);
    }

    /// <summary>
    /// Returns the unblocked incomplete tasks for <paramref name="activePhaseId"/>:
    /// the next incomplete <see cref="ProjectExecutionMode.Sequential"/> task plus all incomplete <see cref="ProjectExecutionMode.Async"/> tasks.
    /// </summary>
    public static IReadOnlyList<ProjectTask> GetUnblockedTasks(
        string activePhaseId,
        IEnumerable<ProjectTask> tasks)
    {
        var incomplete = tasks
            .Where(t => t.PhaseId == activePhaseId && !t.IsCompleted)
            .OrderBy(t => t.OrderIndex)
            .ToArray();

        var firstSequential = incomplete.FirstOrDefault(t => t.ExecutionMode == ProjectExecutionMode.Sequential);
        var asyncTasks = incomplete.Where(t => t.ExecutionMode == ProjectExecutionMode.Async);

        var result = new List<ProjectTask>();
        if (firstSequential is not null)
        {
            result.Add(firstSequential);
        }

        result.AddRange(asyncTasks);
        return result.OrderBy(t => t.OrderIndex).ToArray();
    }
}
