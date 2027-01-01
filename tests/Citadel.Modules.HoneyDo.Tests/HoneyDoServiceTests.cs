using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.HoneyDo.Data;
using Citadel.Modules.HoneyDo.Services;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.HoneyDo.Tests;

public sealed class HoneyDoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<HoneyDoDbContext> _dbOptions;

    public HoneyDoServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<HoneyDoDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = new HoneyDoDbContext(_dbOptions);
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task ToggleRecurringChore_ShouldEmitTaskCompleted_AndSpawnNextOccurrence()
    {
        await using var db = new HoneyDoDbContext(_dbOptions);
        var service = new HoneyDoService(db);

        var chore = await service.CreateChoreAsync(
            "Clean cat box",
            requestedBy: "Partner",
            area: "Utility",
            priority: TaskPriority.High,
            isLowImpact: true,
            recurrenceDays: 1);

        var outcome = await service.ToggleChoreAsync(chore.Id, "corr-hd-1");
        outcome.Should().NotBeNull();
        outcome!.Chore.IsCompleted.Should().BeTrue();
        outcome.NextRecurringChore.Should().NotBeNull();
        outcome.NextRecurringChore!.IsCompleted.Should().BeFalse();
        outcome.EmittedEvents.Should().ContainSingle(e => e.EventType == "TaskCompleted");
        outcome.EmittedEvents[0].PayloadJson.Should().Contain("Household");

        var projected = await service.GetCitadelTasksAsync();
        projected.Should().ContainSingle(t => t.Title == "[Utility] Clean cat box" && t.Tags!.Contains("low-hanging-fruit"));
    }

    [Fact]
    public async Task Ingest_And_ExternalPlannerCompletion_ShouldSyncCleanly()
    {
        await using var db = new HoneyDoDbContext(_dbOptions);
        var service = new HoneyDoService(db);

        var ingested = await service.IngestAsync(new IngestItemDto("Take out trash !high @Garage ~weekly #chores", "honey-do"));
        ingested.Area.Should().Be("Garage");
        ingested.Priority.Should().Be(TaskPriority.High);
        ingested.RecurrenceDays.Should().Be(7);

        var syncEvents = await service.BuildPlannerSyncEventsAsync();
        syncEvents.Should().ContainSingle();
        syncEvents[0].PayloadJson.Should().Contain("synced-from:honey-do");

        var completedFromPlanner = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "TaskCompleted",
            "planner",
            DateTimeOffset.UtcNow,
            "corr-hd-2",
            """{"Id":"pln-9","Title":"[Garage] Take out trash","SyncedFrom":"honey-do","Tags":["synced-from:honey-do"]}""");

        (await service.HandleExternalEventAsync(completedFromPlanner)).Should().BeTrue();

        var all = await service.GetChoresAsync();
        all.Should().Contain(c => c.Id == ingested.Id && c.IsCompleted);
        all.Should().Contain(c => c.Id != ingested.Id && c.Title == "Take out trash" && !c.IsCompleted);
    }

    public void Dispose() => _connection.Dispose();
}
