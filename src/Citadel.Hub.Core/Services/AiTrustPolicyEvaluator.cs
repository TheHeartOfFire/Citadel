using Citadel.Contracts.Enums;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Services;

/// <summary>
/// Enforces Citadel's zero-trust per-module AI sharing policy.
/// </summary>
public sealed class AiTrustPolicyEvaluator : IAiTrustPolicyEvaluator
{
    /// <inheritdoc />
    public AiAccessDecision Evaluate(ModuleRegistration module, AiInferenceTarget target)
    {
        ArgumentNullException.ThrowIfNull(module);

        if (!module.IsEnabled)
        {
            return new AiAccessDecision(false, false, $"Module '{module.ModuleId}' is disabled.");
        }

        return (module.AiTrustTier, target) switch
        {
            (AiTrustTier.Off, _) =>
                new AiAccessDecision(false, false, "AI access is disabled (Off) for this module."),

            (AiTrustTier.LocalOnly, AiInferenceTarget.Local) =>
                new AiAccessDecision(true, false, "Permitted for local inference."),

            (AiTrustTier.LocalOnly, AiInferenceTarget.Cloud) =>
                new AiAccessDecision(false, false, "Cloud inference is blocked by LocalOnly trust tier."),

            (AiTrustTier.RedactedCloud, AiInferenceTarget.Local) =>
                new AiAccessDecision(true, false, "Permitted for local inference without redaction."),

            (AiTrustTier.RedactedCloud, AiInferenceTarget.Cloud) =>
                new AiAccessDecision(true, true, "Permitted for cloud inference with mandatory PII/amount redaction."),

            (AiTrustTier.FullCloud, _) =>
                new AiAccessDecision(true, false, "Permitted by explicit FullCloud user opt-in."),

            _ => new AiAccessDecision(false, false, "Unsupported AI trust tier.")
        };
    }
}
