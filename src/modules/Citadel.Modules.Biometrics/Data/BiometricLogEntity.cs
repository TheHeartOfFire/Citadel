namespace Citadel.Modules.Biometrics.Data;

/// <summary>
/// EF Core entity for a biometric check-in in <c>biometrics.db</c>.
/// </summary>
public sealed class BiometricLogEntity
{
    /// <summary>Unique log identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Calendar date of the check-in.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Optional hours of sleep.</summary>
    public double? SleepHours { get; set; }

    /// <summary>Optional heart rate variability in milliseconds.</summary>
    public int? HrvMs { get; set; }

    /// <summary>Optional resting heart rate in beats per minute.</summary>
    public int? RestingHrBpm { get; set; }

    /// <summary>Subjective energy level (1–10).</summary>
    public int EnergyLevel { get; set; } = 7;

    /// <summary>Optional body weight in pounds.</summary>
    public double? WeightLbs { get; set; }

    /// <summary>Optional daily step count.</summary>
    public int? Steps { get; set; }

    /// <summary>Optional private notes.</summary>
    public string? Notes { get; set; }

    /// <summary>UTC timestamp when recorded.</summary>
    public DateTimeOffset RecordedUtc { get; set; }
}
