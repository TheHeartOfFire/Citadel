using System.Net;
using System.Text;
using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Services;
using Citadel.Hub.Infrastructure.Discovery;
using FluentAssertions;

namespace Citadel.Hub.Infrastructure.Tests;

public sealed class LocalModuleDiscoveryServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-disc-{Guid.NewGuid():N}");

    [Fact]
    public async Task ScanAsync_WhenDirectoryDoesNotExist_ShouldReturnZero()
    {
        var registry = new ModuleRegistry();
        var service = new LocalModuleDiscoveryService(registry, new HttpClient(), _tempDir);

        var count = await service.ScanAsync();

        count.Should().Be(0);
    }

    [Fact]
    public async Task ScanAsync_ShouldRegisterFreshModulesAndSkipStaleOrCorruptFiles()
    {
        Directory.CreateDirectory(_tempDir);
        var now = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);

        var freshHeartbeat = new ModuleDiscoveryHeartbeat("budget", 1234, new Uri("http://localhost:5101/citadel/manifest"), now.AddSeconds(-10));
        var staleHeartbeat = new ModuleDiscoveryHeartbeat("old-app", 5678, new Uri("http://localhost:5199/citadel/manifest"), now.AddMinutes(-10));

        await File.WriteAllTextAsync(Path.Combine(_tempDir, "budget.json"), JsonSerializer.Serialize(freshHeartbeat, CitadelJsonOptions.Default));
        await File.WriteAllTextAsync(Path.Combine(_tempDir, "old-app.json"), JsonSerializer.Serialize(staleHeartbeat, CitadelJsonOptions.Default));
        await File.WriteAllTextAsync(Path.Combine(_tempDir, "corrupt.json"), "{ not valid json");

        var manifestJson = JsonSerializer.Serialize(
            new ModuleManifest("budget", "Personal Budget", "0.1.0", "Budget", "http://localhost:5101", [ModuleCapability.Metrics]),
            CitadelJsonOptions.Default);

        var handler = new StubHandler(req =>
        {
            req.RequestUri!.ToString().Should().Be("http://localhost:5101/citadel/manifest");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(manifestJson, Encoding.UTF8, "application/json")
            };
        });

        var registry = new ModuleRegistry(clock);
        var service = new LocalModuleDiscoveryService(registry, new HttpClient(handler), _tempDir, clock);

        var count = await service.ScanAsync(staleAfter: TimeSpan.FromMinutes(2));

        count.Should().Be(1);
        var registered = await registry.GetAsync("budget");
        registered.Should().NotBeNull();
        registered!.BaseAddress.Should().Be(new Uri("http://localhost:5101/"));
        (await registry.GetAsync("old-app")).Should().BeNull();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
