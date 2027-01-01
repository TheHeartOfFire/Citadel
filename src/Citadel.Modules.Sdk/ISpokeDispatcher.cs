using Citadel.Contracts.Models;

namespace Citadel.Modules.Sdk;

/// <summary>
/// Dispatches cross-module events and ingest items to other locally discovered Citadel spoke modules.
/// </summary>
public interface ISpokeDispatcher
{
    /// <summary>
    /// Broadcasts <paramref name="events"/> to all other locally discovered spokes (<c>POST /citadel/events</c>).
    /// Failures to reach offline spokes are isolated so the caller is never blocked.
    /// </summary>
    Task PublishEventsAsync(IEnumerable<CitadelEventEnvelope> events, CancellationToken ct = default);

    /// <summary>
    /// Sends an <see cref="IngestItemDto"/> to <paramref name="targetModuleId"/> (<c>POST /citadel/ingest</c>).
    /// Returns <see langword="null"/> if the target spoke is offline or rejects the item.
    /// </summary>
    Task<CompiledTaskDto?> SendIngestAsync(string targetModuleId, IngestItemDto item, CancellationToken ct = default);
}
