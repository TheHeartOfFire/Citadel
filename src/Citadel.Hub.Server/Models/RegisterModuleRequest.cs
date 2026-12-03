using Citadel.Contracts.Models;

namespace Citadel.Hub.Server.Models;

/// <summary>
/// Request payload for registering or updating a Citadel module via <c>POST /api/modules/register</c>.
/// </summary>
/// <param name="BaseAddress">Base HTTP URI of the module.</param>
/// <param name="Manifest">Module manifest describing its capabilities.</param>
public sealed record RegisterModuleRequest(Uri BaseAddress, ModuleManifest Manifest);
