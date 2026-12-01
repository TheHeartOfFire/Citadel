namespace Citadel.Contracts.Enums;

/// <summary>
/// Indicates the planning horizon an item or intention belongs to.
/// </summary>
public enum IntentionScope
{
    /// <summary>General backlog or unscheduled item.</summary>
    None,

    /// <summary>Focused for today's execution.</summary>
    Daily,

    /// <summary>Aligned with the current week's intention.</summary>
    Weekly,

    /// <summary>Aligned with a monthly milestone.</summary>
    Monthly
}
