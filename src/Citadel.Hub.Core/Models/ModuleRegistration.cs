using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;

namespace Citadel.Hub.Core.Models;

/// <summary>
/// Represents a module registered with the Citadel Hub, combining its advertised
/// <see cref="ModuleManifest"/> with Hub-managed user preferences and health state.
/// </summary>
/// <param name="ModuleId">Unique module identifier (matches <see cref="ModuleManifest.Id"/>).</param>
/// <param name="BaseAddress">Base HTTP URI where the module serves <c>/citadel/*</c> endpoints.</param>
/// <param name="Manifest">Latest manifest retrieved from the module.</param>
/// <param name="AiTrustTier">User-configured AI data sharing tier for this module.</param>
/// <param name="ThemeOverrideId">Optional per-module theme identifier overriding the suite theme.</param>
/// <param name="IsEnabled">Whether the Hub actively queries and routes to this module.</param>
/// <param name="RegisteredUtc">UTC timestamp when the module was first registered.</param>
/// <param name="LastSeenUtc">UTC timestamp when the module was last contacted or re-registered.</param>
/// <param name="LastHealth">Most recent health snapshot reported by the module.</param>
public sealed record ModuleRegistration(
    string ModuleId,
    Uri BaseAddress,
    ModuleManifest Manifest,
    AiTrustTier AiTrustTier,
    string? ThemeOverrideId,
    bool IsEnabled,
    DateTimeOffset RegisteredUtc,
    DateTimeOffset? LastSeenUtc = null,
    ModuleHealthDto? LastHealth = null)
{
    /// <summary>
    /// Determines whether this module advertises support for the specified <paramref name="capability"/>.
    /// </summary>
    /// <param name="capability">The capability to check.</param>
    /// <returns><c>true</c> if supported; otherwise <c>false</c>.</returns>
    public bool Supports(ModuleCapability capability) =>
        Manifest.Capabilities.Contains(capability);
}
