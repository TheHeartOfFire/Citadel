namespace Citadel.Contracts.Models;

/// <summary>
/// Represents the health status returned by a module's <c>GET /citadel/health</c> endpoint.
/// </summary>
/// <param name="ModuleId">Identifier of the reporting module.</param>
/// <param name="Status">Health state string (typically <c>Healthy</c>, <c>Degraded</c>, or <c>Unhealthy</c>).</param>
/// <param name="TimestampUtc">UTC timestamp when the health check was evaluated.</param>
/// <param name="Detail">Optional human-readable diagnostic detail.</param>
public sealed record ModuleHealthDto(
    string ModuleId,
    string Status,
    DateTimeOffset TimestampUtc,
    string? Detail = null);
