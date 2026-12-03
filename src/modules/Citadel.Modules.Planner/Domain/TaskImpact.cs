namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Indicates the attention level required by a <see cref="PlannerTask"/>.
/// </summary>
public enum TaskImpact
{
    /// <summary>Quick, low-friction task suitable for spare bandwidth windows.</summary>
    LowImpact,

    /// <summary>Requires dedicated concentration or a scheduled block.</summary>
    Focused
}
