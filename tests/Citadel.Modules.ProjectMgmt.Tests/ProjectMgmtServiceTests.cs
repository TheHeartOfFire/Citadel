using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.ProjectMgmt.Data;
using Citadel.Modules.ProjectMgmt.Domain;
using Citadel.Modules.ProjectMgmt.Services;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.ProjectMgmt.Tests;

public sealed class ProjectMgmtServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ProjectMgmtDbContext> _dbOptions;

    public ProjectMgmtServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ProjectMgmtDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = new ProjectMgmtDbContext(_dbOptions);
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task Ingest_Toggle_And_Metrics_ShouldAdvancePhaseAndEmitEvents()
    {
        await using var db = new ProjectMgmtDbContext(_dbOptions);
        var service = new ProjectMgmtService(db);

        var project = await service.CreateProjectAsync("Citadel v1.0");
        var (_, phases, _) = await service.GetSnapshotAsync();
        var phase1 = phases.Single(p => p.ProjectId == project.Id);

        var t1 = await service.AddTaskAsync(phase1.Id, "Build Core", ProjectExecutionMode.Sequential, TaskPriority.High);
        var t2 = await service.AddTaskAsync(phase1.Id, "Write Docs", ProjectExecutionMode.Async, TaskPriority.Low);

        var unblocked = await service.GetUnblockedCitadelTasksAsync();
        unblocked.Should().HaveCount(2);
        unblocked.Single(t => t.Title.Contains("Write Docs")).Tags.Should().Contain("low-hanging-fruit");

        var outcome1 = await service.ToggleTaskAsync(t1.Id, "corr-pm-1");
        outcome1!.EmittedEvents.Should().ContainSingle(e => e.EventType == "TaskCompleted");

        var outcome2 = await service.ToggleTaskAsync(t2.Id, "corr-pm-2");
        outcome2!.EmittedEvents.Should().Contain(e => e.EventType == "PhaseCompleted");

        var metrics = await service.GetMetricCardsAsync();
        metrics.Should().Contain(m => m.Id == "pm-phase-progress" && m.Value == "100%");

        var ingested = await service.IngestAsync(new IngestItemDto("Polish README ~async +Writing", "project-mgmt"));
        ingested.ExecutionMode.Should().Be(ProjectExecutionMode.Async);
    }

    [Fact]
    public async Task UpdateAndDeleteProject_ShouldModifyDetailsAndCascadeDeletePhasesAndTasks()
    {
        await using var db = new ProjectMgmtDbContext(_dbOptions);
        var service = new ProjectMgmtService(db);

        var project = await service.CreateProjectAsync("Temp Project", "Initial notes");
        var updated = await service.UpdateProjectAsync(project.Id, "Renamed Project", "Detailed overview");

        updated.Should().NotBeNull();
        updated!.Name.Should().Be("Renamed Project");
        updated.Description.Should().Be("Detailed overview");

        var deleted = await service.DeleteProjectAsync(project.Id);
        deleted.Should().BeTrue();
        (await service.DeleteProjectAsync(project.Id)).Should().BeFalse();

        var (projects, phases, tasks) = await service.GetSnapshotAsync();
        projects.Should().NotContain(p => p.Id == project.Id);
        phases.Should().NotContain(ph => ph.ProjectId == project.Id);
        tasks.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildPlannerIngestItem_And_ToggleEvent_ShouldCarryProjectContextAndPriority()
    {
        await using var db = new ProjectMgmtDbContext(_dbOptions);
        var service = new ProjectMgmtService(db);

        var project = await service.CreateProjectAsync("Citadel");
        var (_, phases, _) = await service.GetSnapshotAsync();
        var phase1 = phases.Single(p => p.ProjectId == project.Id);
        var task = await service.AddTaskAsync(phase1.Id, "Wire Event Bus", ProjectExecutionMode.Async, TaskPriority.High, "Architecture");

        var ingest = await service.BuildPlannerIngestItemAsync(task.Id);
        ingest.Should().NotBeNull();
        ingest!.TargetModuleId.Should().Be("planner");
        ingest.Priority.Should().Be(TaskPriority.High);
        ingest.RawText.Should().Contain("[Citadel] Wire Event Bus");
        ingest.RawText.Should().Contain("!high");
        ingest.RawText.Should().Contain("+Architecture");
        ingest.Tags.Should().Contain("low-hanging-fruit");

        var outcome = await service.ToggleTaskAsync(task.Id, "corr-sync-1");
        var evt = outcome!.EmittedEvents.Single(e => e.EventType == "TaskCompleted");
        evt.PayloadJson.Should().Contain(project.Id);
        evt.PayloadJson.Should().Contain("High");
    }

    public void Dispose() => _connection.Dispose();
}
