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

    public void Dispose() => _connection.Dispose();
}
