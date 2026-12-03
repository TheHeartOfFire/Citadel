namespace Citadel.Hub.App.Theming;

/// <summary>
/// Semantic design-token definition for a Citadel suite or module theme.
/// </summary>
public sealed record CitadelThemeDefinition(
    string Id,
    string Name,
    bool IsDark,
    bool IsHighContrast,
    string SurfacePrimary,
    string SurfaceSecondary,
    string SurfaceElevated,
    string TextPrimary,
    string TextSecondary,
    string AccentPrimary,
    string AccentGlow,
    string StatusSuccess,
    string StatusWarning,
    string StatusDanger,
    string BorderSubtle,
    double CornerRadius = 8,
    string FontFamily = "Inter, Segoe UI, sans-serif");
