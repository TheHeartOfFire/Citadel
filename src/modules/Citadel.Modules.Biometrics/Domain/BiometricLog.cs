namespace Citadel.Modules.Biometrics.Domain;

/// <summary>
/// Represents a single personal biometric telemetry check-in.
/// </summary>
public sealed record BiometricLog(
    string Id,
    DateOnly Date,
    double? SleepHours,
    int? HrvMs,
    int? RestingHrBpm,
    int EnergyLevel,
    double? WeightLbs,
    int? Steps,
    string? Notes,
    DateTimeOffset RecordedUtc,
    int ReadinessScore);
