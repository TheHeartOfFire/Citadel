using System.Net.Http.Json;
using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Models;

namespace Citadel.Modules.Sdk;

/// <summary>
/// <see cref="ISpokeDispatcher"/> implementation that resolves running Citadel spokes
/// from their local discovery heartbeat files (<c>%AppData%/Citadel/discovery/*.json</c>).
/// </summary>
public sealed class DiscoverySpokeDispatcher : ISpokeDispatcher
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _discoveryDirectory;

    /// <summary>Initializes a new <see cref="DiscoverySpokeDispatcher"/>.</summary>
    public DiscoverySpokeDispatcher(IHttpClientFactory httpClientFactory, string? discoveryDirectory = null)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _discoveryDirectory = string.IsNullOrWhiteSpace(discoveryDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel", "discovery")
            : discoveryDirectory;
    }

    /// <inheritdoc />
    public async Task PublishEventsAsync(IEnumerable<CitadelEventEnvelope> events, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        var eventList = events as IReadOnlyList<CitadelEventEnvelope> ?? events.ToArray();
        if (eventList.Count == 0)
        {
            return;
        }

        var spokes = DiscoverSpokes();
        if (spokes.Count == 0)
        {
            return;
        }

        var client = CreateClient();
        foreach (var envelope in eventList)
        {
            var targets = spokes
                .Where(s => !string.Equals(s.ModuleId, envelope.SourceModuleId, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            var deliveries = targets.Select(async target =>
            {
                try
                {
                    var endpoint = new Uri(target.BaseUri, "citadel/events");
                    using var resp = await client.PostAsJsonAsync(endpoint, envelope, CitadelJsonOptions.Default, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    // Offline or restarting spokes must never break the emitting module.
                }
            });

            await Task.WhenAll(deliveries);
        }
    }

    /// <inheritdoc />
    public async Task<CompiledTaskDto?> SendIngestAsync(
        string targetModuleId,
        IngestItemDto item,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetModuleId);
        ArgumentNullException.ThrowIfNull(item);

        var target = DiscoverSpokes()
            .FirstOrDefault(s => string.Equals(s.ModuleId, targetModuleId, StringComparison.OrdinalIgnoreCase));
        if (target is null)
        {
            return null;
        }

        try
        {
            var client = CreateClient();
            var endpoint = new Uri(target.BaseUri, "citadel/ingest");
            using var resp = await client.PostAsJsonAsync(endpoint, item, CitadelJsonOptions.Default, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            return await resp.Content.ReadFromJsonAsync<CompiledTaskDto>(CitadelJsonOptions.Default, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private HttpClient CreateClient()
    {
        var client = _httpClientFactory.CreateClient(nameof(DiscoverySpokeDispatcher));
        client.Timeout = TimeSpan.FromSeconds(3);
        return client;
    }

    private IReadOnlyList<DiscoveredSpoke> DiscoverSpokes()
    {
        if (!Directory.Exists(_discoveryDirectory))
        {
            return [];
        }

        var result = new List<DiscoveredSpoke>();
        foreach (var file in Directory.EnumerateFiles(_discoveryDirectory, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var doc = JsonSerializer.Deserialize<HeartbeatRecord>(json, CitadelJsonOptions.Default);
                if (doc is null || string.IsNullOrWhiteSpace(doc.ModuleId) || doc.ManifestUrl is null)
                {
                    continue;
                }

                var baseUri = new Uri(doc.ManifestUrl.GetLeftPart(UriPartial.Authority).TrimEnd('/') + "/");
                result.Add(new DiscoveredSpoke(doc.ModuleId, baseUri));
            }
            catch
            {
                // Ignore malformed or concurrently rewritten heartbeat files.
            }
        }

        return result;
    }

    private sealed record HeartbeatRecord(string? ModuleId, Uri? ManifestUrl);
    private sealed record DiscoveredSpoke(string ModuleId, Uri BaseUri);
}
