namespace Citadel.Hub.Core.Models;

/// <summary>
/// Records a non-fatal failure when querying a single module during Hub aggregation.
/// </summary>
/// <param name="ModuleId">Identifier of the module that failed to respond.</param>
/// <param name="Reason">Diagnostic summary of the failure.</param>
public sealed record ModuleFailure(string ModuleId, string Reason);
