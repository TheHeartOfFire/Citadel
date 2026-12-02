using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;

namespace Citadel.Hub.Infrastructure.Discovery;

/// <summary>
/// Scans a local discovery directory for module heartbeat files and registers active modules
/// with <see cref="IModuleRegistry"/>.
/// </summary>
public sealed class LocalModuleDiscoveryService
{
    private readonly IModuleRegistry _registry;
    private readonly HttpClient _httpClient;
    private readonly string _discoveryDirectory;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, DateTime> _lastWriteUtcByFile = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new <see cref="LocalModuleDiscoveryService"/>.
    /// </summary>
    /// <param name="registry">Module registry to populate.</param>
    /// <param name="httpClient">HTTP client used to fetch module manifests.</param>
    /// <param name="discoveryDirectory">Optional directory path (defaults to <c>%AppData%/Citadel/discovery</c>).</param>
    /// <param name="timeProvider">Optional time provider for deterministic staleness checks.</param>
    public LocalModuleDiscoveryService(
        IModuleRegistry registry,
        HttpClient httpClient,
        string? discoveryDirectory = null,
        TimeProvider? timeProvider = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _discoveryDirectory = string.IsNullOrWhiteSpace(discoveryDirectory)
            ? GetDefaultDiscoveryDirectory()
            : discoveryDirectory;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Returns the default OS-specific discovery directory (<c>%AppData%/Citadel/discovery</c>).
    /// </summary>
    public static string GetDefaultDiscoveryDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Citadel",
            "discovery");

    /// <summary>
    /// Scans the discovery directory for valid, non-stale heartbeat files, fetches each module's
    /// manifest, and registers it with the Hub.
    /// </summary>
    /// <param name="staleAfter">Optional maximum heartbeat age; older heartbeats are skipped.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of modules successfully registered during this scan.</returns>
    public async Task<int> ScanAsync(TimeSpan? staleAfter = null, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_discoveryDirectory))
        {
            return 0;
        }

        var now = _timeProvider.GetUtcNow();
        var discovered = 0;

        foreach (var file in Directory.EnumerateFiles(_discoveryDirectory, "*.json"))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var lastWriteUtc = File.GetLastWriteTimeUtc(file);
            if (_lastWriteUtcByFile.TryGetValue(file, out var cachedWriteUtc) && cachedWriteUtc == lastWriteUtc)
            {
                continue;
            }

            var heartbeat = await TryReadHeartbeatAsync(file, cancellationToken);
            _lastWriteUtcByFile[file] = lastWriteUtc;

            if (heartbeat is null || (staleAfter.HasValue && now - heartbeat.UpdatedUtc > staleAfter.Value))
            {
                continue;
            }

            if (await TryRegisterFromHeartbeatAsync(heartbeat, cancellationToken))
            {
                discovered++;
            }
        }

        return discovered;
    }

    private static async Task<ModuleDiscoveryHeartbeat?> TryReadHeartbeatAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(filePath);
            return await JsonSerializer.DeserializeAsync<ModuleDiscoveryHeartbeat>(
                stream,
                CitadelJsonOptions.Default,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<bool> TryRegisterFromHeartbeatAsync(
        ModuleDiscoveryHeartbeat heartbeat,
        CancellationToken cancellationToken)
    {
        try
        {
            var baseAddress = new Uri($"{heartbeat.ManifestUrl.Scheme}://{heartbeat.ManifestUrl.Authority}/");
            var existing = await _registry.GetAsync(heartbeat.ModuleId, cancellationToken);
            if (existing is not null && existing.BaseAddress == baseAddress)
            {
                return false;
            }

            var manifest = await _httpClient.GetFromJsonAsync<ModuleManifest>(
                heartbeat.ManifestUrl,
                CitadelJsonOptions.Default,
                cancellationToken);

            if (manifest is null)
            {
                return false;
            }

            await _registry.RegisterAsync(baseAddress, manifest, cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }
}
