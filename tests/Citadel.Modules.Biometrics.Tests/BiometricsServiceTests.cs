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

    public void Dispose() => _connection.Dispose();
}
