using System.Collections.Concurrent;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Services;

/// <summary>
/// Routes cross-module domain events to enabled <c>Events</c>-capable modules
/// with <see cref="CitadelEventEnvelope.EventId"/> deduplication and graceful failure isolation.
/// </summary>
public sealed class EventRouter : IEventRouter
{
    private readonly IModuleRegistry _registry;
    private readonly IModuleClient _client;
    private readonly ConcurrentDictionary<Guid, byte> _seenEventIds = new();

    /// <summary>
    /// Initializes a new <see cref="EventRouter"/>.
    /// </summary>
    /// <param name="registry">Module registry.</param>
    /// <param name="client">Module transport client.</param>
    public EventRouter(IModuleRegistry registry, IModuleClient client)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <inheritdoc />
    public async Task<EventRouteResult> PublishAsync(
        CitadelEventEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (!_seenEventIds.TryAdd(envelope.EventId, 0))
        {
            return new EventRouteResult(envelope.EventId, WasDuplicate: true, DeliveredCount: 0, Failures: []);
        }

        var targets = (await _registry.GetEnabledByCapabilityAsync(ModuleCapability.Events, cancellationToken))
            .Where(m => !string.Equals(m.ModuleId, envelope.SourceModuleId, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (targets.Length == 0)
        {
            return new EventRouteResult(envelope.EventId, WasDuplicate: false, DeliveredCount: 0, Failures: []);
        }

        var deliveryTasks = targets.Select(async target =>
        {
            try
            {
                var ok = await _client.PublishEventAsync(target, envelope, cancellationToken);
                return (Delivered: ok, Failure: ok ? null : new ModuleFailure(target.ModuleId, "Module rejected event."));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (Delivered: false, Failure: new ModuleFailure(target.ModuleId, ex.Message));
            }
        });

        var outcomes = await Task.WhenAll(deliveryTasks);
        var deliveredCount = outcomes.Count(o => o.Delivered);
        var failures = outcomes.Where(o => o.Failure is not null).Select(o => o.Failure!).ToArray();

        return new EventRouteResult(envelope.EventId, WasDuplicate: false, deliveredCount, failures);
    }
}
