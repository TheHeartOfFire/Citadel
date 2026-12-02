namespace Citadel.Hub.Core.Models;

/// <summary>
/// Result of evaluating whether a module's data may be shared with an AI inference target.
/// </summary>
/// <param name="IsAllowed"><c>true</c> if the module's data may be sent to the requested target.</param>
/// <param name="RequiresRedaction"><c>true</c> if PII, names, and exact financial figures must be redacted first.</param>
/// <param name="Reason">Human-readable explanation of the policy decision.</param>
public sealed record AiAccessDecision(
    bool IsAllowed,
    bool RequiresRedaction,
    string Reason);
