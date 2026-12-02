using Citadel.Contracts.Enums;

namespace Citadel.Hub.Infrastructure.Persistence;

/// <summary>
/// EF Core persistence entity representing a registered Citadel module and its Hub settings.
/// </summary>
public sealed class ModuleRegistrationEntity
{
    /// <summary>Primary key matching <see cref="Citadel.Hub.Core.Models.ModuleRegistration.ModuleId"/>.</summary>
    public string ModuleId { get; set; } = string.Empty;

    /// <summary>Module base HTTP address.</summary>
    public string BaseAddress { get; set; } = string.Empty;

    /// <summary>JSON-serialized <see cref="Citadel.Contracts.Models.ModuleManifest"/>.</summary>
    public string ManifestJson { get; set; } = string.Empty;

    /// <summary>User-configured AI trust tier.</summary>
    public AiTrustTier AiTrustTier { get; set; } = AiTrustTier.Off;

    /// <summary>Optional per-module theme override identifier.</summary>
    public string? ThemeOverrideId { get; set; }

    /// <summary>Whether this module is enabled in the Hub.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>UTC timestamp when first registered.</summary>
    public DateTimeOffset RegisteredUtc { get; set; }

    /// <summary>UTC timestamp when last contacted or re-registered.</summary>
    public DateTimeOffset? LastSeenUtc { get; set; }
}
