using System.Net.Http.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace Citadel.Modules.Sdk.Tests;

public sealed class CitadelModuleSdkTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-sdk-{Guid.NewGuid():N}");

    [Fact]
    public async Task UseCitadelSpoke_ShouldMapManifestHealthAndWriteDiscoveryHeartbeat()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddCitadelModuleDefaults();

        await using var app = builder.Build();
        var manifest = new ModuleManifest(
            Id: "test-spoke",
            Name: "Test Spoke",
            Version: "0.1.0",
            Description: "SDK test spoke",
            LaunchUrl: string.Empty,
            Capabilities: [ModuleCapability.Tasks]);

        app.UseCitadelSpoke(manifest, discoveryDirectory: _tempDir);
        await app.StartAsync();

        var client = app.GetTestClient();
        var fetchedManifest = await client.GetFromJsonAsync<ModuleManifest>("/citadel/manifest", CitadelJsonOptions.Default);
        var fetchedHealth = await client.GetFromJsonAsync<ModuleHealthDto>("/citadel/health", CitadelJsonOptions.Default);

        fetchedManifest.Should().NotBeNull();
        fetchedManifest!.Id.Should().Be("test-spoke");
        fetchedManifest.Capabilities.Should().Contain(ModuleCapability.Tasks);
        fetchedHealth.Should().NotBeNull();
        fetchedHealth!.Status.Should().Be("Healthy");

        var heartbeatFile = Path.Combine(_tempDir, "test-spoke.json");
        File.Exists(heartbeatFile).Should().BeTrue();

        await app.StopAsync();
        File.Exists(heartbeatFile).Should().BeFalse();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
