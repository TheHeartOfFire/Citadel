using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Biometrics.Data;
using Citadel.Modules.Biometrics.Domain;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Biometrics.Services;

/// <summary>
/// Manages local-first personal biometric check-ins, readiness scoring, and privacy-safe Hub metrics.
/// </summary>
public sealed class BiometricsService
{
    /// <summary>Canonical Citadel module identifier.</summary>
    public const string ModuleId = "biometrics";

    private readonly BiometricsDbContext _db;

    /// <summary>Initializes a new <see cref="BiometricsService"/>.</summary>
    public BiometricsService(BiometricsDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    /// <summary>Records a new biometric check-in.</summary>
    public async Task<BiometricLog> LogEntryAsync(
        DateOnly? date = null,
        double? sleepHours = null,
        int? hrvMs = null,
        int? restingHrBpm = null,
        int energyLevel = 7,
        double? weightLbs = null,
        int? steps = null,
        string? notes = null,
        CancellationToken ct = default)
    {
        var entity = new BiometricLogEntity
        {
            Id = $"bio-{Guid.NewGuid():N}"[..12],
            Date = date ?? DateOnly.FromDateTime(DateTime.UtcNow),
            SleepHours = sleepHours,
            HrvMs = hrvMs,
            RestingHrBpm = restingHrBpm,
            EnergyLevel = Math.Clamp(energyLevel, 1, 10),
            WeightLbs = weightLbs,
            Steps = steps,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            RecordedUtc = DateTimeOffset.UtcNow
        };

        _db.Logs.Add(entity);
        await _db.SaveChangesAsync(ct);

        var baselineHrv = await GetBaselineHrvAsync(ct);
        return ToModel(entity, baselineHrv);
    }

    /// <summary>
    /// Upserts a daily check-in by <paramref name="date"/>, merging only non-null incoming metrics
    /// (used by Samsung Health imports and automated watch sync webhooks).
    /// </summary>
    public async Task<BiometricLog> UpsertByDateAsync(
        DateOnly date,
        double? sleepHours = null,
        int? hrvMs = null,
        int? restingHrBpm = null,
        int? energyLevel = null,
        double? weightLbs = null,
        int? steps = null,
        string? notes = null,
        CancellationToken ct = default)
    {
        var entity = await _db.Logs.FirstOrDefaultAsync(l => l.Date == date, ct);
        if (entity is null)
        {
            entity = new BiometricLogEntity
            {
                Id = $"bio-{Guid.NewGuid():N}"[..12],
                Date = date,
                EnergyLevel = Math.Clamp(energyLevel ?? 7, 1, 10),
                RecordedUtc = DateTimeOffset.UtcNow
            };
            _db.Logs.Add(entity);
        }

        if (sleepHours.HasValue) entity.SleepHours = sleepHours.Value;
        if (hrvMs.HasValue) entity.HrvMs = hrvMs.Value;
        if (restingHrBpm.HasValue) entity.RestingHrBpm = restingHrBpm.Value;
        if (energyLevel.HasValue) entity.EnergyLevel = Math.Clamp(energyLevel.Value, 1, 10);
        if (weightLbs.HasValue) entity.WeightLbs = weightLbs.Value;
        if (steps.HasValue) entity.Steps = steps.Value;
        if (!string.IsNullOrWhiteSpace(notes)) entity.Notes = notes.Trim();
        entity.RecordedUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        var baselineHrv = await GetBaselineHrvAsync(ct);
        return ToModel(entity, baselineHrv);
    }

    /// <summary>Imports a batch of parsed Samsung Health daily records by merging on date.</summary>
    public async Task<int> ImportSamsungHealthRecordsAsync(
        IEnumerable<SamsungHealthDayRecord> records,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(records);

        var count = 0;
        foreach (var r in records)
        {
            await UpsertByDateAsync(
                r.Date,
                r.SleepHours,
                r.HrvMs,
                r.RestingHrBpm,
                energyLevel: null,
                r.WeightLbs,
                r.Steps,
                notes: null,
                ct);
            count++;
        }

        return count;
    }

    /// <summary>Updates an existing biometric check-in.</summary>
    public async Task<BiometricLog?> UpdateEntryAsync(
        string id,
        DateOnly date,
        double? sleepHours,
        int? hrvMs,
        int? restingHrBpm,
        int energyLevel,
        double? weightLbs,
        int? steps,
        string? notes,
        CancellationToken ct = default)
    {
        var entity = await _db.Logs.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null)
        {
            return null;
        }

        entity.Date = date;
        entity.SleepHours = sleepHours;
        entity.HrvMs = hrvMs;
        entity.RestingHrBpm = restingHrBpm;
        entity.EnergyLevel = Math.Clamp(energyLevel, 1, 10);
        entity.WeightLbs = weightLbs;
        entity.Steps = steps;
        entity.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        await _db.SaveChangesAsync(ct);
        var baselineHrv = await GetBaselineHrvAsync(ct);
        return ToModel(entity, baselineHrv);
    }

    /// <summary>Deletes a biometric check-in by ID.</summary>
    public async Task<bool> DeleteEntryAsync(string id, CancellationToken ct = default)
    {
        var entity = await _db.Logs.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null)
        {
            return false;
        }

        _db.Logs.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Returns biometric check-ins ordered newest-first.</summary>
    public async Task<IReadOnlyList<BiometricLog>> GetLogsAsync(CancellationToken ct = default)
    {
        var rows = await _db.Logs.AsNoTracking().ToListAsync(ct);
        var baselineHrv = ComputeBaselineHrv(rows);

        return rows
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.RecordedUtc)
            .Select(r => ToModel(r, baselineHrv))
            .ToArray();
    }

    /// <summary>Builds privacy-safe <see cref="MetricCardDto"/> telemetry cards for the Hub overview.</summary>
    public async Task<IReadOnlyList<MetricCardDto>> GetMetricCardsAsync(CancellationToken ct = default)
    {
        var logs = await GetLogsAsync(ct);
        var latest = logs.FirstOrDefault();
        var recent7 = logs.Take(7).ToArray();

        var readiness = latest is null ? "--" : $"{latest.ReadinessScore}%";
        var bandwidth = latest is null ? "No Check-In" : RecoveryCalculator.GetBandwidthRecommendation(latest.ReadinessScore);
        var sleepAvg = recent7.Where(l => l.SleepHours.HasValue).Select(l => l.SleepHours!.Value).DefaultIfEmpty().Average();
        var sleepVal = recent7.Any(l => l.SleepHours.HasValue) ? sleepAvg.ToString("0.0") : "--";
        var hrvVal = latest?.HrvMs?.ToString() ?? "--";
        var rhrVal = latest?.RestingHrBpm?.ToString() ?? "--";

        return
        [
            new MetricCardDto("bio-readiness", ModuleId, "Readiness", readiness, bandwidth, Category: MetricCategory.Biometrics),
            new MetricCardDto("bio-sleep", ModuleId, "7d Avg Sleep", sleepVal, "hrs", Category: MetricCategory.Biometrics),
            new MetricCardDto("bio-hrv", ModuleId, "Latest HRV", hrvVal, "ms", Category: MetricCategory.Biometrics),
            new MetricCardDto("bio-rhr", ModuleId, "Resting HR", rhrVal, "bpm", Category: MetricCategory.Biometrics)
        ];
    }

    /// <summary>Builds a privacy-safe <see cref="CitadelEventEnvelope"/> when telemetry is logged.</summary>
    public static CitadelEventEnvelope BuildBiometricLoggedEvent(BiometricLog log, string? correlationId = null) =>
        new(
            Guid.NewGuid(),
            "BiometricsLogged",
            ModuleId,
            log.RecordedUtc,
            string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId,
            JsonSerializer.Serialize(
                new
                {
                    log.Date,
                    log.ReadinessScore,
                    Bandwidth = RecoveryCalculator.GetBandwidthRecommendation(log.ReadinessScore)
                },
                CitadelJsonOptions.Default));

    private async Task<double?> GetBaselineHrvAsync(CancellationToken ct)
    {
        var rows = await _db.Logs.AsNoTracking().ToListAsync(ct);
        return ComputeBaselineHrv(rows);
    }

    private static double? ComputeBaselineHrv(IEnumerable<BiometricLogEntity> rows)
    {
        var hrvValues = rows.Where(r => r.HrvMs.HasValue).Select(r => (double)r.HrvMs!.Value).Take(14).ToArray();
        return hrvValues.Length == 0 ? null : hrvValues.Average();
    }

    private static BiometricLog ToModel(BiometricLogEntity e, double? baselineHrv) =>
        new(
            e.Id,
            e.Date,
            e.SleepHours,
            e.HrvMs,
            e.RestingHrBpm,
            e.EnergyLevel,
            e.WeightLbs,
            e.Steps,
            e.Notes,
            e.RecordedUtc,
            RecoveryCalculator.CalculateReadiness(e.SleepHours, e.HrvMs, e.RestingHrBpm, e.EnergyLevel, baselineHrv));
}
