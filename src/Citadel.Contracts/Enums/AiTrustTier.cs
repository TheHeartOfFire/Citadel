namespace Citadel.Contracts.Enums;

/// <summary>
/// Controls how much data from a module may be shared with the optional <c>Citadel.AI</c> module.
/// </summary>
public enum AiTrustTier
{
    /// <summary>Module data is never shared with any AI provider.</summary>
    Off,

    /// <summary>Only local-only models (e.g., Ollama, ONNX) may inspect module data.</summary>
    LocalOnly,

    /// <summary>PII, names, and exact financial figures are redacted before cloud inference.</summary>
    RedactedCloud,

    /// <summary>Explicit user opt-in allowing unredacted context to configured cloud providers.</summary>
    FullCloud
}
