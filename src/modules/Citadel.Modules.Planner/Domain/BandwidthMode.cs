namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Describes how rigid or flexible a scheduled <see cref="TimeBlock"/> is.
/// </summary>
public enum BandwidthMode
{
    /// <summary>Primary commitment that still leaves room for low-hanging fruit during lulls.</summary>
    Elastic,

    /// <summary>Dedicated focus block for intentional tasks.</summary>
    Focused,

    /// <summary>Protected personal or leisure time.</summary>
    Leisure
}
