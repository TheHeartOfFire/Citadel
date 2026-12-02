namespace Citadel.Hub.Infrastructure.Discovery;

/// <summary>
/// Represents a local heartbeat file written by a standalone Citadel module
/// into <c>%AppData%/Citadel/discovery/*.json</c> for zero-config Hub discovery.
/// </summary>
/// <param name="ModuleId">Unique module identifier.</param>
/// <param name="ProcessId">Operating system process ID of the running module.</param>
/// <param name="ManifestUrl">Full URL to the module's <c>/citadel/manifest</c> endpoint.</param>
/// <param name="UpdatedUtc">UTC timestamp when the heartbeat was last refreshed.</param>
public sealed record ModuleDiscoveryHeartbeat(
    string ModuleId,
    int ProcessId,
    Uri ManifestUrl,
    DateTimeOffset UpdatedUtc);
