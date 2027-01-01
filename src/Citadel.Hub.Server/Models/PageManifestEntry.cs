namespace Citadel.Hub.Server.Models;

/// <summary>
/// Describes a Citadel spoke module's display name, recommended alias path, and live webpage endpoints
/// for external reverse proxies or local server portals.
/// </summary>
public sealed record PageManifestEntry(
    string ModuleId,
    string Name,
    string AliasPath,
    string BaseUrl,
    string PageUrl,
    string? SidebarUrl,
    string ManifestUrl,
    string HealthUrl,
    bool IsOnline);
