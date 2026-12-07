namespace Citadel.Contracts.Enums;

/// <summary>
/// Declarative widget types rendered natively inside the Hub's Module Side Panel.
/// </summary>
public enum SidebarWidgetKind
{
    /// <summary>Section heading text.</summary>
    Heading,

    /// <summary>Informational body text.</summary>
    Text,

    /// <summary>Key-value metric badge.</summary>
    Metric,

    /// <summary>Interactive button invoking a module endpoint.</summary>
    ActionButton,

    /// <summary>Checkable toggle item invoking a module endpoint.</summary>
    ToggleItem
}
