using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;

namespace Citadel.Hub.App.ViewModels;

/// <summary>
/// View-friendly wrapper around <see cref="SidebarWidgetDto"/> for native Avalonia data templates.
/// </summary>
public sealed class SidebarWidgetViewModel(SidebarWidgetDto dto)
{
    /// <summary>Underlying declarative widget DTO.</summary>
    public SidebarWidgetDto Dto { get; } = dto;

    /// <summary>Widget display label.</summary>
    public string Label => Dto.Label;

    /// <summary>Optional widget value.</summary>
    public string? Value => Dto.Value;

    /// <summary>Optional checked state.</summary>
    public bool IsChecked => Dto.IsChecked ?? false;

    /// <summary>True when this widget is a section heading.</summary>
    public bool IsHeading => Dto.Kind == SidebarWidgetKind.Heading;

    /// <summary>True when this widget is informational text.</summary>
    public bool IsText => Dto.Kind == SidebarWidgetKind.Text;

    /// <summary>True when this widget is a metric badge.</summary>
    public bool IsMetric => Dto.Kind == SidebarWidgetKind.Metric;

    /// <summary>True when this widget is an action button.</summary>
    public bool IsActionButton => Dto.Kind == SidebarWidgetKind.ActionButton;

    /// <summary>True when this widget is a checkable toggle item.</summary>
    public bool IsToggleItem => Dto.Kind == SidebarWidgetKind.ToggleItem;
}
