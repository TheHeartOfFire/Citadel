namespace Citadel.Contracts.Models;

/// <summary>
/// Declarative native sidebar payload returned by <c>GET /citadel/sidebar/ui</c>.
/// </summary>
public sealed record SidebarPanelDto(
    string ModuleId,
    string Title,
    IReadOnlyList<SidebarWidgetDto> Widgets);
