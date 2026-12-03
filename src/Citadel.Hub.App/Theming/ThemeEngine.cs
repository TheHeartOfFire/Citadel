using System.Text.Json;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Citadel.Contracts.Conventions;

namespace Citadel.Hub.App.Theming;

/// <summary>
/// Loads built-in and drop-in JSON themes (<c>%AppData%/Citadel/themes/*.json</c>)
/// and applies semantic design tokens to Avalonia's active <see cref="Application.Resources"/>.
/// </summary>
public sealed class ThemeEngine : IThemeEngine
{
    private static readonly JsonSerializerOptions ThemeJsonOptions = new(CitadelJsonOptions.Default)
    {
        WriteIndented = true
    };

    private readonly Dictionary<string, CitadelThemeDefinition> _themes = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _themesDirectory;

    /// <summary>
    /// Initializes a new <see cref="ThemeEngine"/>.
    /// </summary>
    /// <param name="themesDirectory">Optional directory for custom <c>*.json</c> theme files.</param>
    public ThemeEngine(string? themesDirectory = null)
    {
        _themesDirectory = string.IsNullOrWhiteSpace(themesDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel", "themes")
            : themesDirectory;

        foreach (var preset in BuiltInThemes.All)
        {
            _themes[preset.Id] = preset;
        }

        LoadCustomThemes();
        CurrentTheme = BuiltInThemes.HeartfireDark;
    }

    /// <inheritdoc />
    public CitadelThemeDefinition CurrentTheme { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<CitadelThemeDefinition> AvailableThemes =>
        _themes.Values.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <inheritdoc />
    public event EventHandler<CitadelThemeDefinition>? ThemeChanged;

    /// <inheritdoc />
    public bool ApplyTheme(string themeId)
    {
        if (string.IsNullOrWhiteSpace(themeId) || !_themes.TryGetValue(themeId, out var theme))
        {
            return false;
        }

        CurrentTheme = theme;
        ApplyToAvaloniaApplication(theme);
        ThemeChanged?.Invoke(this, theme);
        return true;
    }

    /// <inheritdoc />
    public string ResolveThemeIdForModule(string? moduleOverrideId) =>
        !string.IsNullOrWhiteSpace(moduleOverrideId) && _themes.TryGetValue(moduleOverrideId, out var resolved)
            ? resolved.Id
            : CurrentTheme.Id;

    /// <summary>
    /// Serializes a <see cref="CitadelThemeDefinition"/> to shareable indented JSON.
    /// </summary>
    public static string ExportThemeJson(CitadelThemeDefinition theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        return JsonSerializer.Serialize(theme, ThemeJsonOptions);
    }

    private void LoadCustomThemes()
    {
        if (!Directory.Exists(_themesDirectory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(_themesDirectory, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var theme = JsonSerializer.Deserialize<CitadelThemeDefinition>(json, ThemeJsonOptions);
                if (theme is not null && !string.IsNullOrWhiteSpace(theme.Id))
                {
                    _themes[theme.Id] = theme;
                }
            }
            catch
            {
                // Ignore malformed drop-in theme files so startup never fails.
            }
        }
    }

    private static void ApplyToAvaloniaApplication(CitadelThemeDefinition theme)
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        void Apply()
        {
            app.RequestedThemeVariant = theme.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
            var res = app.Resources;

            SetBrush(res, "CitadelSurfacePrimary", theme.SurfacePrimary);
            SetBrush(res, "CitadelSurfaceSecondary", theme.SurfaceSecondary);
            SetBrush(res, "CitadelSurfaceElevated", theme.SurfaceElevated);
            SetBrush(res, "CitadelTextPrimary", theme.TextPrimary);
            SetBrush(res, "CitadelTextSecondary", theme.TextSecondary);
            SetBrush(res, "CitadelAccentPrimary", theme.AccentPrimary);
            SetBrush(res, "CitadelAccentGlow", theme.AccentGlow);
            SetBrush(res, "CitadelStatusSuccess", theme.StatusSuccess);
            SetBrush(res, "CitadelStatusWarning", theme.StatusWarning);
            SetBrush(res, "CitadelStatusDanger", theme.StatusDanger);
            SetBrush(res, "CitadelBorderSubtle", theme.BorderSubtle);
            res["CitadelCornerRadius"] = new CornerRadius(theme.CornerRadius);
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    private static void SetBrush(Avalonia.Controls.IResourceDictionary resources, string key, string hex)
    {
        if (Color.TryParse(hex, out var color))
        {
            resources[key] = new SolidColorBrush(color);
        }
    }
}
