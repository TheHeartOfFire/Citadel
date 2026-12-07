using Citadel.Contracts.Enums;

namespace Citadel.Contracts.Models;

/// <summary>
/// Declarative UI widget inside a <see cref="SidebarPanelDto"/>.
/// </summary>
public sealed record SidebarWidgetDto(
    string Id,
    SidebarWidgetKind Kind,
    string Label,
    string? Value = null,
    string? ActionMethod = null,
    string? ActionPath = null,
    bool? IsChecked = null);
