using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Evaluates zero-trust AI data-sharing policies for registered Citadel modules.
/// </summary>
public interface IAiTrustPolicyEvaluator
{
    /// <summary>
    /// Determines whether data from <paramref name="module"/> may be sent to <paramref name="target"/>
    /// and whether redaction is required.
    /// </summary>
    AiAccessDecision Evaluate(ModuleRegistration module, AiInferenceTarget target);
}
