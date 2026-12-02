namespace Citadel.Hub.Core.Models;

/// <summary>
/// Specifies where AI inference will be executed when evaluating module data access.
/// </summary>
public enum AiInferenceTarget
{
    /// <summary>On-device local model (e.g., Ollama, LM Studio, or ONNX) with zero external network calls.</summary>
    Local,

    /// <summary>External cloud LLM provider API.</summary>
    Cloud
}
