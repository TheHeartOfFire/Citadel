namespace Citadel.Modules.ProjectMgmt.Domain;

/// <summary>
/// Specifies whether a project task runs sequentially in order or asynchronously as low-hanging fruit.
/// </summary>
public enum ProjectExecutionMode
{
    /// <summary>Blocks subsequent sequential tasks in the same phase until completed.</summary>
    Sequential,

    /// <summary>Unblocked immediately within the active phase and suitable for spare bandwidth.</summary>
    Async
}
