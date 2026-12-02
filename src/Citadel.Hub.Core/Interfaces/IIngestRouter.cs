using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Routes quick-capture items from the Hub to their target <c>Ingest</c>-capable module.
/// </summary>
public interface IIngestRouter
{
    /// <summary>
    /// Validates the target module and delivers <paramref name="item"/> to <c>POST /citadel/ingest</c>.
    /// </summary>
    Task<IngestRouteResult> RouteAsync(
        IngestItemDto item,
        string? correlationId = null,
        CancellationToken cancellationToken = default);
}
