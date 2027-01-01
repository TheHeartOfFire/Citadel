using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Planner.Data;
using Citadel.Modules.Planner.Domain;
using Citadel.Modules.Planner.Services;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Planner.Tests;

public sealed class PlannerServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<PlannerDbContext> _dbOptions;

    public PlannerServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<PlannerDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = new PlannerDbContext(_dbOptions);
        db.Database.EnsureCreated();
    }

    [Fact]
    public void QuickCaptureParser_ShouldExtractPriorityScopeSkillAndTags()
    {
        var item = new IngestItemDto("Fix login bug !high @today +Coding #backend #urgent", "planner");
        var parsed = QuickCaptureParser.Parse(item);

        parsed.Title.Should().Be("Fix login bug");
        parsed.Priority.Should().Be(TaskPriority.High);
        parsed.Scope.Should().Be(IntentionScope.Daily);
        parsed.SkillName.Should().Be("Coding");
        parsed.Tags.Should().BeEquivalentTo(["backend", "urgent"]);
    }

    [Fact]
    public async Task ToggleTaskAsync_ShouldSupportBackdating_AwardSkillXp_AndProvideHistorySummary()
    {
        await using var db = new PlannerDbContext(_dbOptions);
        var service = new PlannerService(db);

        var created = await service.CreateTaskAsync(
            "Clean garage",
            priority: TaskPriority.High,
            impact: TaskImpact.LowImpact,
            skillName: "Household");

        var twoDaysAgo = new DateTimeOffset(2026, 11, 30, 15, 0, 0, TimeSpan.Zero);
        var outcome = await service.ToggleTaskAsync(created.Id, completedAtUtc: twoDaysAgo);

        outcome.Should().NotBeNull();
        outcome!.Task.IsCompleted.Should().BeTrue();
        outcome.Task.CompletedUtc.Should().Be(twoDaysAgo);
        outcome.XpAwarded.Should().Be(50);
        outcome.EmittedEvents.Should().Contain(e => e.EventType == "TaskCompleted");
        outcome.EmittedEvents.Should().Contain(e => e.EventType == "SkillLeveledUp");

        var summary = await service.GetHistorySummaryAsync(
            twoDaysAgo.AddDays(-1),
            twoDaysAgo.AddDays(1));

        summary.CompletedCount.Should().Be(1);
        summary.TotalXp.Should().Be(50);
        summary.Skills.Should().ContainSingle(s => s.Name == "Household" && s.Level == 2);
    }

    [Fact]
    public async Task Projects_And_Habits_ShouldPersistRotateAndAwardStreakXp()
    {
        await using var db = new PlannerDbContext(_dbOptions);
        var service = new PlannerService(db);
        var now = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

        var p1 = await service.AddProjectAsync("Citadel Hub", rotationOrder: 1);
        var p2 = await service.AddProjectAsync("Cookbook", rotationOrder: 2);

        await service.MarkProjectFocusedAsync(p1.Id, now.AddDays(-1));
        await service.MarkProjectFocusedAsync(p2.Id, now.AddDays(-5));

        var focus = await service.GetProjectFocusAsync(now);
        focus.ActiveProject!.Id.Should().Be(p2.Id);

        var habit = await service.CreateHabitAsync("Morning Walk", "Fitness");
        var checkIn = await service.CheckInHabitAsync(habit.Id, DateOnly.FromDateTime(now.UtcDateTime));

        checkIn.Should().NotBeNull();
        checkIn!.CurrentStreak.Should().Be(1);

        var metrics = await service.GetMetricCardsAsync();
        metrics.Should().Contain(m => m.Id == "planner-habit-streak" && m.Value == "1");

        var rpg = await service.GetRpgProfileAsync();
        rpg.TotalXp.Should().BeGreaterThanOrEqualTo(30);
        rpg.BestStreakDays.Should().Be(1);
        rpg.Skills.Should().ContainSingle(s => s.Name == "Fitness" && s.ProgressPercent >= 0);
    }

    [Fact]
    public async Task HandleExternalEventAsync_ShouldSyncProjects_AwardRpgXp_AndDeduplicate()
    {
        await using var db = new PlannerDbContext(_dbOptions);
        var service = new PlannerService(db);

        var createdEvt = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "ProjectCreated",
            "project-mgmt",
            DateTimeOffset.UtcNow,
            "corr-1",
            """{"Id":"prj-citadel1","Name":"Citadel","IsCompleted":false}""");

        (await service.HandleExternalEventAsync(createdEvt)).Should().BeTrue();
        (await service.HandleExternalEventAsync(createdEvt)).Should().BeFalse();

        var focus = await service.GetProjectFocusAsync();
        focus.ActiveProject.Should().NotBeNull();
        focus.ActiveProject!.Id.Should().Be("prj-citadel1");
        focus.ActiveProject.Name.Should().Be("Citadel");

        var taskDoneEvt = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "TaskCompleted",
            "project-mgmt",
            DateTimeOffset.UtcNow,
            "corr-2",
            """{"Id":"ptk-1","Title":"Wire Bus","Skill":"Architecture","Priority":"High","ProjectId":"prj-citadel1"}""");

        (await service.HandleExternalEventAsync(taskDoneEvt)).Should().BeTrue();
        (await service.HandleExternalEventAsync(taskDoneEvt)).Should().BeFalse();

        var rpg = await service.GetRpgProfileAsync();
        rpg.Skills.Should().ContainSingle(s => s.Name == "Architecture" && s.TotalXp == 50);

        var updatedProject = await db.Projects.SingleAsync(p => p.Id == "prj-citadel1");
        updatedProject.LastFocusedUtc.Should().NotBeNull();

        var deletedEvt = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "ProjectDeleted",
            "project-mgmt",
            DateTimeOffset.UtcNow,
            "corr-3",
            """{"Id":"prj-citadel1"}""");

        (await service.HandleExternalEventAsync(deletedEvt)).Should().BeTrue();
        (await db.Projects.CountAsync()).Should().Be(0);

        var syncTaskEvt1 = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "ProjectTaskSynced",
            "project-mgmt",
            DateTimeOffset.UtcNow,
            "corr-4",
            """{"Title":"[Citadel] Build Core","Priority":"High","Impact":"Focused","Skill":"Architecture","Tags":["core","synced-from:project-mgmt"]}""");
        var syncTaskEvt2 = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "ProjectTaskSynced",
            "project-mgmt",
            DateTimeOffset.UtcNow,
            "corr-5",
            """{"Title":"[Citadel] Build Core","Priority":"High","Impact":"Focused","Skill":"Architecture","Tags":["core","synced-from:project-mgmt"]}""");

        (await service.HandleExternalEventAsync(syncTaskEvt1)).Should().BeTrue();
        (await service.HandleExternalEventAsync(syncTaskEvt2)).Should().BeTrue();

        var allTasks = await service.GetAllTasksAsync();
        allTasks.Should().ContainSingle(t => t.Title == "[Citadel] Build Core" && t.Impact == TaskImpact.Focused);

        var hubProjected = await service.GetHubProjectedTasksAsync();
        hubProjected.Should().NotContain(t => t.Title == "[Citadel] Build Core");

        var syncedCompletedEvt = new CitadelEventEnvelope(
            Guid.NewGuid(),
            "TaskCompleted",
            "project-mgmt",
            DateTimeOffset.UtcNow,
            "corr-6",
            """{"Id":"ptk-2","Title":"Build Core","Skill":"Architecture","Priority":"High"}""");
        (await service.HandleExternalEventAsync(syncedCompletedEvt)).Should().BeTrue();

        var afterComplete = await service.GetAllTasksAsync();
        var syncedRow = afterComplete.Single(t => t.Title == "[Citadel] Build Core");
        syncedRow.IsCompleted.Should().BeTrue();

        var plannerOriginated = await service.CreateTaskAsync(
            "[Citadel] Reverse Sync",
            tags: ["synced-from:project-mgmt"]);
        var toggleOutcome = await service.ToggleTaskAsync(plannerOriginated.Id, "corr-rev-1");
        var emitted = toggleOutcome!.EmittedEvents.Single(e => e.EventType == "TaskCompleted");
        emitted.PayloadJson.Should().Contain("\"syncedFrom\":\"project-mgmt\"");
    }

    public void Dispose() => _connection.Dispose();
}
