using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Routes cross-module domain events with idempotency and graceful degradation.
/// </summary>
public interface IEventRouter
{
    /// <summary>
    /// Publishes an event envelope to all enabled <c>Events</c>-capable modules other than the source module.
    /// </summary>
    Task<EventRouteResult> PublishAsync(
        CitadelEventEnvelope envelope,
        CancellationToken cancellationToken = default);
}
