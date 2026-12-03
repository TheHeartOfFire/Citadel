namespace Citadel.Hub.App.Theming;

/// <summary>
/// Built-in Citadel theme presets including Heartfire, Standard, High Contrast, and Color-Blind Safe palettes.
/// </summary>
public static class BuiltInThemes
{
    /// <summary>Default mystic blue-white fire, smokey obsidian, and purple Heartfire dark theme.</summary>
    public static CitadelThemeDefinition HeartfireDark { get; } = new(
        Id: "heartfire-dark",
        Name: "Heartfire Dark",
        IsDark: true,
        IsHighContrast: false,
        SurfacePrimary: "#050510",
        SurfaceSecondary: "#11051F",
        SurfaceElevated: "#1A1429",
        TextPrimary: "#E6F1FF",
        TextSecondary: "#AEB9CC",
        AccentPrimary: "#5865F2",
        AccentGlow: "#9B5CDB",
        StatusSuccess: "#38BDF8",
        StatusWarning: "#FBBF24",
        StatusDanger: "#F87171",
        BorderSubtle: "#2C2540",
        CornerRadius: 10);

    /// <summary>Ice-white fire and mystic purple Heartfire light theme.</summary>
    public static CitadelThemeDefinition HeartfireLight { get; } = new(
        Id: "heartfire-light",
        Name: "Heartfire Light",
        IsDark: false,
        IsHighContrast: false,
        SurfacePrimary: "#F4F8FF",
        SurfaceSecondary: "#E9EFFA",
        SurfaceElevated: "#FFFFFF",
        TextPrimary: "#0B0A14",
        TextSecondary: "#475569",
        AccentPrimary: "#3B49DF",
        AccentGlow: "#7C3AED",
        StatusSuccess: "#0284C7",
        StatusWarning: "#B45309",
        StatusDanger: "#B91C1C",
        BorderSubtle: "#CBD5E1",
        CornerRadius: 10);

    /// <summary>Neutral slate standard dark theme.</summary>
    public static CitadelThemeDefinition StandardDark { get; } = new(
        Id: "standard-dark",
        Name: "Standard Dark",
        IsDark: true,
        IsHighContrast: false,
        SurfacePrimary: "#111827",
        SurfaceSecondary: "#1F2937",
        SurfaceElevated: "#293548",
        TextPrimary: "#F9FAFB",
        TextSecondary: "#9CA3AF",
        AccentPrimary: "#3B82F6",
        AccentGlow: "#60A5FA",
        StatusSuccess: "#22C55E",
        StatusWarning: "#F59E0B",
        StatusDanger: "#EF4444",
        BorderSubtle: "#374151");

    /// <summary>Neutral crisp standard light theme.</summary>
    public static CitadelThemeDefinition StandardLight { get; } = new(
        Id: "standard-light",
        Name: "Standard Light",
        IsDark: false,
        IsHighContrast: false,
        SurfacePrimary: "#F8FAFC",
        SurfaceSecondary: "#E2E8F0",
        SurfaceElevated: "#FFFFFF",
        TextPrimary: "#0F172A",
        TextSecondary: "#475569",
        AccentPrimary: "#2563EB",
        AccentGlow: "#3B82F6",
        StatusSuccess: "#16A34A",
        StatusWarning: "#D97706",
        StatusDanger: "#DC2626",
        BorderSubtle: "#CBD5E1");

    /// <summary>WCAG AAA high-contrast dark accessibility theme.</summary>
    public static CitadelThemeDefinition HighContrastDark { get; } = new(
        Id: "high-contrast-dark",
        Name: "High Contrast Dark",
        IsDark: true,
        IsHighContrast: true,
        SurfacePrimary: "#000000",
        SurfaceSecondary: "#0D0D0D",
        SurfaceElevated: "#1A1A1A",
        TextPrimary: "#FFFFFF",
        TextSecondary: "#E5E5E5",
        AccentPrimary: "#FFD600",
        AccentGlow: "#FFEE58",
        StatusSuccess: "#00E676",
        StatusWarning: "#FFD600",
        StatusDanger: "#FF5252",
        BorderSubtle: "#FFFFFF",
        CornerRadius: 4);

    /// <summary>WCAG AAA high-contrast light accessibility theme.</summary>
    public static CitadelThemeDefinition HighContrastLight { get; } = new(
        Id: "high-contrast-light",
        Name: "High Contrast Light",
        IsDark: false,
        IsHighContrast: true,
        SurfacePrimary: "#FFFFFF",
        SurfaceSecondary: "#F2F2F2",
        SurfaceElevated: "#FFFFFF",
        TextPrimary: "#000000",
        TextSecondary: "#1A1A1A",
        AccentPrimary: "#0033CC",
        AccentGlow: "#0044FF",
        StatusSuccess: "#006400",
        StatusWarning: "#8B4500",
        StatusDanger: "#B00020",
        BorderSubtle: "#000000",
        CornerRadius: 4);

    /// <summary>Okabe-Ito color-blind safe palette avoiding red/green ambiguity.</summary>
    public static CitadelThemeDefinition ColorBlindSafe { get; } = new(
        Id: "color-blind-safe",
        Name: "Color-Blind Safe",
        IsDark: true,
        IsHighContrast: false,
        SurfacePrimary: "#11161D",
        SurfaceSecondary: "#19212B",
        SurfaceElevated: "#222C3A",
        TextPrimary: "#F3F6FA",
        TextSecondary: "#B0BCCB",
        AccentPrimary: "#56B4E9",
        AccentGlow: "#88CCEE",
        StatusSuccess: "#0072B2",
        StatusWarning: "#E69F00",
        StatusDanger: "#D55E00",
        BorderSubtle: "#334155");

    /// <summary>All built-in theme presets.</summary>
    public static IReadOnlyList<CitadelThemeDefinition> All { get; } =
    [
        HeartfireDark,
        HeartfireLight,
        StandardDark,
        StandardLight,
        HighContrastDark,
        HighContrastLight,
        ColorBlindSafe
    ];
}
