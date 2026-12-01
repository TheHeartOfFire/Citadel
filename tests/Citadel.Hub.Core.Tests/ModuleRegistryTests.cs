using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Services;
using FluentAssertions;

namespace Citadel.Hub.Core.Tests;

public class ModuleRegistryTests
{
    private static ModuleManifest CreateManifest(
        string id,
        ModuleCapability[]? capabilities = null,
        AiTrustTier defaultTrust = AiTrustTier.Off) =>
        new(
            Id: id,
            Name: id,
            Version: "0.1.0",
            Description: "Test module",
            LaunchUrl: $"http://localhost:5000/{id}",
            Capabilities: capabilities ?? [ModuleCapability.Tasks],
            DefaultAiTrustTier: defaultTrust);

    [Fact]
    public async Task RegisterAsync_ShouldStoreModuleWithManifestDefaults()
    {
        var registry = new ModuleRegistry();
        var manifest = CreateManifest("personal-budget", [ModuleCapability.Metrics, ModuleCapability.Calendar], AiTrustTier.LocalOnly);

        var registration = await registry.RegisterAsync(new Uri("http://localhost:5101"), manifest);

        registration.ModuleId.Should().Be("personal-budget");
        registration.IsEnabled.Should().BeTrue();
        registration.AiTrustTier.Should().Be(AiTrustTier.LocalOnly);
        registration.ThemeOverrideId.Should().BeNull();
        registration.Supports(ModuleCapability.Metrics).Should().BeTrue();
        registration.Supports(ModuleCapability.Ingest).Should().BeFalse();
    }

    [Fact]
    public async Task RegisterAsync_WhenReRegisteringExistingModule_ShouldPreserveUserSettings()
    {
        var registry = new ModuleRegistry();
        var initial = CreateManifest("planner", [ModuleCapability.Tasks], AiTrustTier.Off);
        await registry.RegisterAsync(new Uri("http://localhost:5102"), initial);
        await registry.SetAiTrustTierAsync("planner", AiTrustTier.RedactedCloud);
        await registry.SetThemeOverrideAsync("planner", "HighContrastDark");
        await registry.SetEnabledAsync("planner", false);

        var updatedManifest = CreateManifest("planner", [ModuleCapability.Tasks, ModuleCapability.Calendar], AiTrustTier.Off);
        var reRegistered = await registry.RegisterAsync(new Uri("http://localhost:5202"), updatedManifest);

        reRegistered.BaseAddress.Should().Be(new Uri("http://localhost:5202"));
        reRegistered.Manifest.Capabilities.Should().Contain(ModuleCapability.Calendar);
        reRegistered.AiTrustTier.Should().Be(AiTrustTier.RedactedCloud);
        reRegistered.ThemeOverrideId.Should().Be("HighContrastDark");
        reRegistered.IsEnabled.Should().BeFalse();
    }

    [Fact]
    public async Task GetEnabledByCapabilityAsync_ShouldFilterDisabledAndUnsupportedModules()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5101"), CreateManifest("budget", [ModuleCapability.Metrics]));
        await registry.RegisterAsync(new Uri("http://localhost:5102"), CreateManifest("planner", [ModuleCapability.Tasks, ModuleCapability.Metrics]));
        await registry.RegisterAsync(new Uri("http://localhost:5103"), CreateManifest("journal", [ModuleCapability.Ingest]));
        await registry.SetEnabledAsync("budget", false);

        var metricModules = await registry.GetEnabledByCapabilityAsync(ModuleCapability.Metrics);

        metricModules.Select(m => m.ModuleId).Should().Equal("planner");
    }

    [Fact]
    public async Task RemoveAsync_ShouldDeleteModuleAndReturnTrueOnlyWhenPresent()
    {
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(new Uri("http://localhost:5101"), CreateManifest("budget"));

        (await registry.RemoveAsync("budget")).Should().BeTrue();
        (await registry.RemoveAsync("budget")).Should().BeFalse();
        (await registry.GetAsync("budget")).Should().BeNull();
    }
}
