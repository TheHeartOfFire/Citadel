using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Services;

/// <summary>
/// Validates target module eligibility and delivers quick-capture items via <see cref="IModuleClient"/>.
/// </summary>
public sealed class IngestRouter : IIngestRouter
{
    private readonly IModuleRegistry _registry;
    private readonly IModuleClient _client;

    /// <summary>
    /// Initializes a new <see cref="IngestRouter"/>.
    /// </summary>
    /// <param name="registry">Module registry.</param>
    /// <param name="client">Module transport client.</param>
    public IngestRouter(IModuleRegistry registry, IModuleClient client)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <inheritdoc />
    public async Task<IngestRouteResult> RouteAsync(
        IngestItemDto item,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        var cid = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId.Trim();
        var module = await _registry.GetAsync(item.TargetModuleId, cancellationToken);

        if (module is null)
        {
            return new IngestRouteResult(false, item.TargetModuleId, cid, $"Module '{item.TargetModuleId}' is not registered.");
        }

        if (!module.IsEnabled)
        {
            return new IngestRouteResult(false, item.TargetModuleId, cid, $"Module '{item.TargetModuleId}' is disabled.");
        }

        if (!module.Supports(ModuleCapability.Ingest))
        {
            return new IngestRouteResult(false, item.TargetModuleId, cid, $"Module '{item.TargetModuleId}' does not support Ingest.");
        }

        try
        {
            var accepted = await _client.SendIngestAsync(module, item, cid, cancellationToken);
            return accepted
                ? new IngestRouteResult(true, item.TargetModuleId, cid)
                : new IngestRouteResult(false, item.TargetModuleId, cid, $"Module '{item.TargetModuleId}' rejected the ingest item.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new IngestRouteResult(false, item.TargetModuleId, cid, ex.Message);
        }
    }
}
