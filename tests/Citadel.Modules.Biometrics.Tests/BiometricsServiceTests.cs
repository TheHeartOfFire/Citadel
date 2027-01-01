using Citadel.Modules.Biometrics.Data;
using Citadel.Modules.Biometrics.Domain;
using Citadel.Modules.Biometrics.Services;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Biometrics.Tests;

public sealed class BiometricsServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<BiometricsDbContext> _dbOptions;

    public BiometricsServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<BiometricsDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = new BiometricsDbContext(_dbOptions);
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task LogUpdateDelete_And_Metrics_ShouldComputeReadinessAndPrivacySafeEvent()
    {
        await using var db = new BiometricsDbContext(_dbOptions);
        var service = new BiometricsService(db);

        var d1 = new DateOnly(2026, 12, 30);
        var d2 = new DateOnly(2026, 12, 31);

        var log1 = await service.LogEntryAsync(d1, sleepHours: 6.5, hrvMs: 50, restingHrBpm: 62, energyLevel: 6, notes: "Private note");
        var log2 = await service.LogEntryAsync(d2, sleepHours: 8.0, hrvMs: 65, restingHrBpm: 54, energyLevel: 9, weightLbs: 185.4, steps: 9200);

        log2.ReadinessScore.Should().BeGreaterThan(log1.ReadinessScore);
        RecoveryCalculator.GetBandwidthRecommendation(log2.ReadinessScore).Should().Be("High Focus");

        var metrics = await service.GetMetricCardsAsync();
        metrics.Should().Contain(m => m.Id == "bio-hrv" && m.Value == "65");
        metrics.Should().Contain(m => m.Id == "bio-sleep" && m.Value == "7.3");

        var evt = BiometricsService.BuildBiometricLoggedEvent(log1, "corr-bio-1");
        evt.PayloadJson.Should().NotContain("Private note");
        evt.PayloadJson.Should().Contain("readinessScore");

        var updated = await service.UpdateEntryAsync(log1.Id, d1, 7.5, 58, 59, 8, null, 7000, null);
        updated.Should().NotBeNull();
        updated!.EnergyLevel.Should().Be(8);

        (await service.DeleteEntryAsync(log1.Id)).Should().BeTrue();
        (await service.DeleteEntryAsync(log1.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task SamsungHealthImporter_And_UpsertByDate_ShouldMergeMultipleCsvsWithoutOverwritingExistingFields()
    {
        var sleepCsv = """
            com.samsung.shealth.sleep,1,0
            start_time,end_time,sleep_duration
            2026-12-30 23:00:00,2026-12-31 06:30:00,450
            """;

        var pedometerCsv = """
            com.samsung.shealth.tracker.pedometer_day_summary,1,0
            day_time,step_count
            2026-12-31 00:00:00,9120
            """;

        var hrCsv = """
            com.samsung.health.heart_rate,1,0
            start_time,heart_rate
            2026-12-31 04:15:00,54
            2026-12-31 12:15:00,88
            """;

        var parsed = SamsungHealthCsvImporter.ParseCsvFiles(
        [
            ("com.samsung.shealth.sleep.csv", sleepCsv),
            ("com.samsung.shealth.tracker.pedometer_day_summary.csv", pedometerCsv),
            ("com.samsung.health.heart_rate.csv", hrCsv)
        ]);

        parsed.Should().ContainSingle();
        parsed[0].Date.Should().Be(new DateOnly(2026, 12, 31));
        parsed[0].SleepHours.Should().Be(7.5);
        parsed[0].Steps.Should().Be(9120);
        parsed[0].RestingHrBpm.Should().Be(54);

        await using var db = new BiometricsDbContext(_dbOptions);
        var service = new BiometricsService(db);

        // Pre-existing manual energy/notes for 2026-12-31 should be preserved when Samsung Health merges in.
        await service.UpsertByDateAsync(new DateOnly(2026, 12, 31), energyLevel: 9, notes: "Morning run");
        var imported = await service.ImportSamsungHealthRecordsAsync(parsed);
        imported.Should().Be(1);

        var logs = await service.GetLogsAsync();
        logs.Should().ContainSingle();
        logs[0].SleepHours.Should().Be(7.5);
        logs[0].Steps.Should().Be(9120);
        logs[0].RestingHrBpm.Should().Be(54);
        logs[0].EnergyLevel.Should().Be(9);
        logs[0].Notes.Should().Be("Morning run");
    }

    public void Dispose() => _connection.Dispose();
}
