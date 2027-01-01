using Citadel.Contracts.Models;
using Citadel.Modules.Journaling.Data;
using Citadel.Modules.Journaling.Domain;
using Citadel.Modules.Journaling.Services;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Journaling.Tests;

public sealed class JournalingServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<JournalingDbContext> _dbOptions;

    public JournalingServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<JournalingDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = new JournalingDbContext(_dbOptions);
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task CreateUpdateFilterDelete_And_Metrics_ShouldTrackStreakAndMoodPrivacySafely()
    {
        await using var db = new JournalingDbContext(_dbOptions);
        var service = new JournalingService(db);

        var today = new DateTimeOffset(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
        var yesterday = today.AddDays(-1);

        var e1 = await service.CreateEntryAsync("Day One", "Wrapped up the Hub sync.", JournalMood.Focused, ["citadel", "win"], createdUtc: yesterday);
        var e2 = await service.CreateEntryAsync(null, "Grateful for steady progress tonight.", JournalMood.Grateful, ["gratitude"], createdUtc: today);

        e2.WordCount.Should().Be(5);

        var metrics = await service.GetMetricCardsAsync(today);
        metrics.Should().Contain(m => m.Id == "jrn-entries" && m.Value == "2");
        metrics.Should().Contain(m => m.Id == "jrn-streak" && m.Value == "2");

        var filtered = await service.GetEntriesAsync(mood: JournalMood.Grateful, search: "steady");
        filtered.Should().ContainSingle(e => e.Id == e2.Id);

        var updated = await service.UpdateEntryAsync(e1.Id, "Day One Revised", "Wrapped up Hub sync and tests.", JournalMood.Energized, ["citadel"]);
        updated.Should().NotBeNull();
        updated!.Mood.Should().Be(JournalMood.Energized);

        var evt = JournalingService.BuildEntryCreatedEvent(updated, "corr-j1");
        evt.PayloadJson.Should().NotContain("Wrapped up Hub sync");

        (await service.DeleteEntryAsync(e1.Id)).Should().BeTrue();
        (await service.DeleteEntryAsync(e1.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task IngestAsync_ShouldParseMoodAndTags()
    {
        await using var db = new JournalingDbContext(_dbOptions);
        var service = new JournalingService(db);

        var entry = await service.IngestAsync(new IngestItemDto("Finished my evening walk !mood:Energized #health #habit", "journaling"));

        entry.Mood.Should().Be(JournalMood.Energized);
        entry.Content.Should().Be("Finished my evening walk");
        entry.Tags.Should().BeEquivalentTo(["health", "habit"]);
    }

    public void Dispose() => _connection.Dispose();
}
