namespace Citadel.Contracts.Enums;

/// <summary>
/// Categorizes metric cards on the Hub's unified telemetry strip.
/// </summary>
public enum MetricCategory
{
    /// <summary>Personal finance and budgeting metrics.</summary>
    Finance,

    /// <summary>Health, sleep, HRV, and workout biometrics.</summary>
    Biometrics,

    /// <summary>Task completion, deep work hours, and project velocity.</summary>
    Productivity,

    /// <summary>Custom or cross-domain metrics.</summary>
    Custom
}
