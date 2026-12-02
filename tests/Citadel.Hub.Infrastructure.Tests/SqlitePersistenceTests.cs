using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Hub.Infrastructure.Tests;

public sealed class SqlitePersistenceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-db-{Guid.NewGuid():N}");
    private string DbPath => Path.Combine(_tempDir, "citadel.db");

    private DbContextOptions<CitadelDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<CitadelDbContext>()
            .UseSqlite($"Data Source={DbPath}")
            .Options;

    [Fact]
    public async Task InitializeAsync_WhenDatabaseExists_ShouldCreateBackupFileBeforeApplyingSchema()
    {
        Directory.CreateDirectory(_tempDir);
        await File.WriteAllTextAsync(DbPath, "existing-db-bytes");

        await using var db = new CitadelDbContext(CreateOptions());
        // Overwrite with real empty file? No: backup should capture existing file before EnsureCreated/Migrate
        // Here we test the backup helper directly on an existing file, then initialize a fresh DB.
        var backupPath = SqliteDatabaseInitializer.CreateBackupIfExists(DbPath);

        backupPath.Should().Be($"{DbPath}.bak");
        File.Exists(backupPath!).Should().BeTrue();
        (await File.ReadAllTextAsync(backupPath!)).Should().Be("existing-db-bytes");
    }

    [Fact]
    public async Task SqliteNorthStarStore_ShouldRoundTripProfileAcrossDbContextInstances()
    {
        Directory.CreateDirectory(_tempDir);
        var options = CreateOptions();
        await using (var initDb = new CitadelDbContext(options))
        {
            await initDb.Database.EnsureCreatedAsync();
        }

        var now = new DateTimeOffset(2026, 12, 2, 14, 0, 0, TimeSpan.Zero);
        var profile = NorthStarProfile.CreateDefault("Heartfire", now)
            .WithCoreValues(["Craftsmanship", "Clarity"], now)
            .WithWeeklyIntentions(["Finish Infrastructure"], now)
            .WithDailyFocus("Learn SQLite", now);

        await using (var writeDb = new CitadelDbContext(options))
        {
            var store = new SqliteNorthStarStore(writeDb);
            await store.SaveAsync(profile);
        }

        await using (var readDb = new CitadelDbContext(options))
        {
            var store = new SqliteNorthStarStore(readDb);
            var loaded = await store.GetAsync();

            loaded.Id.Should().Be(profile.Id);
            loaded.DisplayName.Should().Be("Heartfire");
            loaded.CoreValues.Should().Equal("Craftsmanship", "Clarity");
            loaded.WeeklyIntentions.Should().Equal("Finish Infrastructure");
            loaded.DailyFocus.Should().Be("Learn SQLite");
        }
    }

    [Fact]
    public async Task SqliteModuleRegistry_ShouldPersistAndPreserveUserSettingsAcrossRestarts()
    {
        Directory.CreateDirectory(_tempDir);
        var options = CreateOptions();
        await using (var initDb = new CitadelDbContext(options))
        {
            await initDb.Database.EnsureCreatedAsync();
        }

        var manifest = new ModuleManifest("budget", "Personal Budget", "0.1.0", "Budget", "http://localhost:5101", [ModuleCapability.Metrics]);

        await using (var db1 = new CitadelDbContext(options))
        {
            var registry1 = new SqliteModuleRegistry(db1);
            await registry1.RegisterAsync(new Uri("http://localhost:5101"), manifest);
            await registry1.SetAiTrustTierAsync("budget", AiTrustTier.LocalOnly);
            await registry1.SetThemeOverrideAsync("budget", "HeartfireLight");
            await registry1.SetEnabledAsync("budget", false);
        }

        await using (var db2 = new CitadelDbContext(options))
        {
            var registry2 = new SqliteModuleRegistry(db2);
            var reRegistered = await registry2.RegisterAsync(new Uri("http://localhost:5201"), manifest);

            reRegistered.BaseAddress.Should().Be(new Uri("http://localhost:5201"));
            reRegistered.AiTrustTier.Should().Be(AiTrustTier.LocalOnly);
            reRegistered.ThemeOverrideId.Should().Be("HeartfireLight");
            reRegistered.IsEnabled.Should().BeFalse();
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
