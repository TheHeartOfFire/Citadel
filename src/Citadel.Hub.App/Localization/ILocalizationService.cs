using System.Globalization;

namespace Citadel.Hub.App.Localization;

/// <summary>
/// Provides runtime-switchable localized UI strings and culture metadata.
/// </summary>
public interface ILocalizationService
{
    /// <summary>Currently active UI culture.</summary>
    CultureInfo CurrentCulture { get; }

    /// <summary>Cultures supported by the Hub UI.</summary>
    IReadOnlyList<CultureInfo> SupportedCultures { get; }

    /// <summary>Raised when <see cref="CurrentCulture"/> changes at runtime.</summary>
    event EventHandler<CultureInfo>? CultureChanged;

    /// <summary>Gets the localized string for <paramref name="key"/>.</summary>
    string GetString(string key);

    /// <summary>Switches the active UI culture at runtime without requiring a restart.</summary>
    void SetCulture(string cultureName);
}
