namespace Citadel.Hub.App.Theming;

/// <summary>
/// Manages active suite themes, drop-in JSON themes, and per-module theme resolution.
/// </summary>
public interface IThemeEngine
{
    /// <summary>Currently active suite theme.</summary>
    CitadelThemeDefinition CurrentTheme { get; }

    /// <summary>All built-in and loaded custom themes.</summary>
    IReadOnlyList<CitadelThemeDefinition> AvailableThemes { get; }

    /// <summary>Raised whenever <see cref="CurrentTheme"/> changes.</summary>
    event EventHandler<CitadelThemeDefinition>? ThemeChanged;

    /// <summary>Applies the theme matching <paramref name="themeId"/> if found.</summary>
    bool ApplyTheme(string themeId);

    /// <summary>Resolves the effective theme ID for a module, falling back to <see cref="CurrentTheme"/>.</summary>
    string ResolveThemeIdForModule(string? moduleOverrideId);
}
