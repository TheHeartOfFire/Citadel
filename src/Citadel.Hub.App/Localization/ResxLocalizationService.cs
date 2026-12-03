using System.Globalization;
using System.Resources;

namespace Citadel.Hub.App.Localization;

/// <summary>
/// <see cref="ResourceManager"/>-backed implementation of <see cref="ILocalizationService"/>
/// reading from embedded <c>.resx</c> dictionaries.
/// </summary>
public sealed class ResxLocalizationService : ILocalizationService
{
    private readonly ResourceManager _resourceManager =
        new("Citadel.Hub.App.Localization.Strings", typeof(ResxLocalizationService).Assembly);

    /// <summary>
    /// Initializes a new <see cref="ResxLocalizationService"/>.
    /// </summary>
    public ResxLocalizationService()
    {
        SupportedCultures =
        [
            CultureInfo.GetCultureInfo("en-US"),
            CultureInfo.GetCultureInfo("es-ES")
        ];
        CurrentCulture = SupportedCultures[0];
    }

    /// <inheritdoc />
    public CultureInfo CurrentCulture { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<CultureInfo> SupportedCultures { get; }

    /// <inheritdoc />
    public event EventHandler<CultureInfo>? CultureChanged;

    /// <inheritdoc />
    public string GetString(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return _resourceManager.GetString(key, CurrentCulture) ?? $"[{key}]";
    }

    /// <inheritdoc />
    public void SetCulture(string cultureName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);

        var culture = CultureInfo.GetCultureInfo(cultureName);
        CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureChanged?.Invoke(this, culture);
    }
}
