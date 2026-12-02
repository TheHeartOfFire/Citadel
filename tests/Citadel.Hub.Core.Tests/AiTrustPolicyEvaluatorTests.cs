using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Core.Services;
using FluentAssertions;

namespace Citadel.Hub.Core.Tests;

public class AiTrustPolicyEvaluatorTests
{
    private static ModuleRegistration ModuleWithTrust(AiTrustTier tier, bool isEnabled = true) =>
        new(
            ModuleId: "personal-budget",
            BaseAddress: new Uri("http://localhost:5101"),
            Manifest: new ModuleManifest("personal-budget", "Budget", "0.1.0", "Budget", "http://localhost:5101", [ModuleCapability.Metrics]),
            AiTrustTier: tier,
            ThemeOverrideId: null,
            IsEnabled: isEnabled,
            RegisteredUtc: DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(AiTrustTier.Off, AiInferenceTarget.Local, false, false)]
    [InlineData(AiTrustTier.Off, AiInferenceTarget.Cloud, false, false)]
    [InlineData(AiTrustTier.LocalOnly, AiInferenceTarget.Local, true, false)]
    [InlineData(AiTrustTier.LocalOnly, AiInferenceTarget.Cloud, false, false)]
    [InlineData(AiTrustTier.RedactedCloud, AiInferenceTarget.Local, true, false)]
    [InlineData(AiTrustTier.RedactedCloud, AiInferenceTarget.Cloud, true, true)]
    [InlineData(AiTrustTier.FullCloud, AiInferenceTarget.Local, true, false)]
    [InlineData(AiTrustTier.FullCloud, AiInferenceTarget.Cloud, true, false)]
    public void Evaluate_ShouldEnforceZeroTrustMatrix(
        AiTrustTier tier,
        AiInferenceTarget target,
        bool expectedAllowed,
        bool expectedRedaction)
    {
        var evaluator = new AiTrustPolicyEvaluator();
        var decision = evaluator.Evaluate(ModuleWithTrust(tier), target);

        decision.IsAllowed.Should().Be(expectedAllowed);
        decision.RequiresRedaction.Should().Be(expectedRedaction);
    }

    [Fact]
    public void Evaluate_WhenModuleIsDisabled_ShouldDenyEvenIfFullCloud()
    {
        var evaluator = new AiTrustPolicyEvaluator();
        var decision = evaluator.Evaluate(ModuleWithTrust(AiTrustTier.FullCloud, isEnabled: false), AiInferenceTarget.Local);

        decision.IsAllowed.Should().BeFalse();
        decision.RequiresRedaction.Should().BeFalse();
    }
}
