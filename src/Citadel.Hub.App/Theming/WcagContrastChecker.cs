using System.Globalization;

namespace Citadel.Hub.App.Theming;

/// <summary>
/// Calculates W3C WCAG 2.1 relative luminance and contrast ratios between hex colors.
/// </summary>
public static class WcagContrastChecker
{
    /// <summary>
    /// Computes the WCAG 2.1 contrast ratio (1.0 to 21.0) between two hex colors (<c>#RRGGBB</c>).
    /// </summary>
    public static double CalculateContrastRatio(string foregroundHex, string backgroundHex)
    {
        var l1 = RelativeLuminance(foregroundHex);
        var l2 = RelativeLuminance(backgroundHex);

        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>Returns <c>true</c> if the contrast ratio meets WCAG AA normal text (4.5:1).</summary>
    public static bool MeetsAa(string foregroundHex, string backgroundHex) =>
        CalculateContrastRatio(foregroundHex, backgroundHex) >= 4.5;

    /// <summary>Returns <c>true</c> if the contrast ratio meets WCAG AAA normal text (7.0:1).</summary>
    public static bool MeetsAaa(string foregroundHex, string backgroundHex) =>
        CalculateContrastRatio(foregroundHex, backgroundHex) >= 7.0;

    private static double RelativeLuminance(string hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hex);

        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
        {
            span = span[1..];
        }

        if (span.Length == 8)
        {
            span = span[2..];
        }

        if (span.Length != 6)
        {
            throw new FormatException($"Invalid hex color '{hex}'. Expected #RRGGBB.");
        }

        var r = Linearize(byte.Parse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        var g = Linearize(byte.Parse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        var b = Linearize(byte.Parse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);

        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
    }

    private static double Linearize(double channel) =>
        channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
}
