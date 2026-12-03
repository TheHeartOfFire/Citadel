using Citadel.Hub.App.Theming;
using FluentAssertions;

namespace Citadel.Hub.App.Tests;

public sealed class ThemeEngineTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-themes-{Guid.NewGuid():N}");

    [Fact]
    public void WcagContrastChecker_ShouldComputeExactBlackWhiteRatio_AndValidateBuiltInThemes()
    {
        var maxRatio = WcagContrastChecker.CalculateContrastRatio("#FFFFFF", "#000000");
        maxRatio.Should().BeApproximately(21.0, 0.05);

        foreach (var theme in BuiltInThemes.All)
        {
            var ratio = WcagContrastChecker.CalculateContrastRatio(theme.TextPrimary, theme.SurfacePrimary);
            ratio.Should().BeGreaterThanOrEqualTo(4.5, because: $"theme '{theme.Id}' must meet WCAG AA text contrast");

            if (theme.IsHighContrast)
            {
                ratio.Should().BeGreaterThanOrEqualTo(7.0, because: $"high-contrast theme '{theme.Id}' must meet WCAG AAA");
            }
        }
    }

    [Fact]
    public void ThemeEngine_ShouldDefaultToHeartfireDark_AndSupportSwitchingAndModuleOverrides()
    {
        var engine = new ThemeEngine(_tempDir);

        engine.CurrentTheme.Id.Should().Be("heartfire-dark");
        engine.AvailableThemes.Should().Contain(t => t.Id == "color-blind-safe");

        var switched = engine.ApplyTheme("heartfire-light");
        switched.Should().BeTrue();
        engine.CurrentTheme.Id.Should().Be("heartfire-light");

        engine.ResolveThemeIdForModule("high-contrast-dark").Should().Be("high-contrast-dark");
        engine.ResolveThemeIdForModule("nonexistent-theme").Should().Be("heartfire-light");
        engine.ResolveThemeIdForModule(null).Should().Be("heartfire-light");
    }

    [Fact]
    public async Task ThemeEngine_ShouldLoadDropInJsonThemesFromDirectory()
    {
        Directory.CreateDirectory(_tempDir);
        var custom = BuiltInThemes.HeartfireDark with
        {
            Id = "obsidian-ember",
            Name = "Obsidian Ember"
        };

        await File.WriteAllTextAsync(
            Path.Combine(_tempDir, "obsidian-ember.json"),
            ThemeEngine.ExportThemeJson(custom),
            TestContext.Current.CancellationToken);

        var engine = new ThemeEngine(_tempDir);

        engine.AvailableThemes.Should().Contain(t => t.Id == "obsidian-ember" && t.Name == "Obsidian Ember");
        engine.ApplyTheme("obsidian-ember").Should().BeTrue();
        engine.CurrentTheme.Name.Should().Be("Obsidian Ember");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
