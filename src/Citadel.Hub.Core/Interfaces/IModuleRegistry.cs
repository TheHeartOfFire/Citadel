using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Manages the set of Citadel modules known to the Hub and their user-configured settings.
/// </summary>
public interface IModuleRegistry
{
    /// <summary>
    /// Registers a module or updates its endpoint and manifest while preserving user settings.
    /// </summary>
    /// <param name="baseAddress">Base HTTP URI of the module.</param>
    /// <param name="manifest">Manifest returned by the module.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The resulting <see cref="ModuleRegistration"/>.</returns>
    Task<ModuleRegistration> RegisterAsync(Uri baseAddress, ModuleManifest manifest, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a registered module by its identifier.
    /// </summary>
    /// <param name="moduleId">Unique module identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The registration if found; otherwise <c>null</c>.</returns>
    Task<ModuleRegistration?> GetAsync(string moduleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all registered modules ordered by <see cref="ModuleRegistration.ModuleId"/>.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Read-only list of all registrations.</returns>
    Task<IReadOnlyList<ModuleRegistration>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all enabled modules that advertise the specified <paramref name="capability"/>.
    /// </summary>
    /// <param name="capability">Required capability.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Read-only list of matching enabled registrations.</returns>
    Task<IReadOnlyList<ModuleRegistration>> GetEnabledByCapabilityAsync(ModuleCapability capability, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enables or disables a registered module.
    /// </summary>
    /// <param name="moduleId">Target module identifier.</param>
    /// <param name="isEnabled">Desired enabled state.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> if the module existed; otherwise <c>false</c>.</returns>
    Task<bool> SetEnabledAsync(string moduleId, bool isEnabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the user-configured <see cref="AiTrustTier"/> for a registered module.
    /// </summary>
    /// <param name="moduleId">Target module identifier.</param>
    /// <param name="trustTier">Desired AI trust tier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> if the module existed; otherwise <c>false</c>.</returns>
    Task<bool> SetAiTrustTierAsync(string moduleId, AiTrustTier trustTier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets or clears a per-module theme override.
    /// </summary>
    /// <param name="moduleId">Target module identifier.</param>
    /// <param name="themeId">Theme identifier, or <c>null</c>/blank to inherit the suite theme.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> if the module existed; otherwise <c>false</c>.</returns>
    Task<bool> SetThemeOverrideAsync(string moduleId, string? themeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a module from the registry.
    /// </summary>
    /// <param name="moduleId">Target module identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> if the module was removed; otherwise <c>false</c>.</returns>
    Task<bool> RemoveAsync(string moduleId, CancellationToken cancellationToken = default);
}
