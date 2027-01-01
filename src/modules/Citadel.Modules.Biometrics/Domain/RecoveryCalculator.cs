namespace Citadel.Modules.Biometrics.Domain;

/// <summary>
/// Computes readiness scores and bandwidth recommendations from biometric telemetry.
/// </summary>
public static class RecoveryCalculator
{
    /// <summary>
    /// Calculates a 0–100 readiness score from sleep, HRV, resting heart rate, and subjective energy.
    /// </summary>
    public static int CalculateReadiness(
        double? sleepHours,
        int? hrvMs,
        int? restingHrBpm,
        int energyLevel,
        double? baselineHrvMs = null)
    {
        var energyScore = Math.Clamp(energyLevel, 1, 10) * 10.0;

        var sleepScore = sleepHours.HasValue
            ? Math.Clamp((sleepHours.Value / 8.0) * 100.0, 20.0, 100.0)
            : energyScore;

        var hrvRef = baselineHrvMs is > 0 ? baselineHrvMs.Value : 55.0;
        var hrvScore = hrvMs.HasValue
            ? Math.Clamp((hrvMs.Value / hrvRef) * 80.0, 25.0, 100.0)
            : energyScore;

        var rhrScore = restingHrBpm.HasValue
            ? Math.Clamp(100.0 - Math.Max(0, restingHrBpm.Value - 55) * 2.0, 30.0, 100.0)
            : energyScore;

        var weighted = (sleepScore * 0.35) + (hrvScore * 0.25) + (rhrScore * 0.15) + (energyScore * 0.25);
        return (int)Math.Round(Math.Clamp(weighted, 0.0, 100.0));
    }

    /// <summary>Maps a readiness score to a Citadel bandwidth recommendation.</summary>
    public static string GetBandwidthRecommendation(int readinessScore) => readinessScore switch
    {
        >= 75 => "High Focus",
        >= 50 => "Steady",
        _ => "Low-Impact / Recovery"
    };
}
