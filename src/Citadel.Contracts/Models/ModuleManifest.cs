using Citadel.Contracts.Enums;

namespace Citadel.Contracts.Models;

/// <summary>
/// Describes a standalone-capable Citadel module and the projections it exposes to the Hub.
/// </summary>
/// <param name="Id">Unique lowercase slug identifier (e.g., <c>personal-budget</c>).</param>
/// <param name="Name">Human-readable display name shown in the Hub.</param>
/// <param name="Version">Semantic version of the module.</param>
/// <param name="Description">Short summary of the module's purpose.</param>
/// <param name="LaunchUrl">URL or deep-link used by the Hub launcher for module-specific work.</param>
/// <param name="Capabilities">Standard projections and event capabilities implemented by this module.</param>
/// <param name="DefaultAiTrustTier">Recommended default <see cref="AiTrustTier"/> for this module's data.</param>
/// <param name="SupportedLocales">BCP 47 locale codes supported by this module (e.g., <c>en-US</c>).</param>
/// <param name="SidebarUrl">Optional compact quick-view URL rendered in the Hub's side panel viewer.</param>
public sealed record ModuleManifest(
    string Id,
    string Name,
    string Version,
    string Description,
    string LaunchUrl,
    IReadOnlyList<ModuleCapability> Capabilities,
    AiTrustTier DefaultAiTrustTier = AiTrustTier.Off,
    IReadOnlyList<string>? SupportedLocales = null,
    string? SidebarUrl = null);
