using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.ProjectMgmt.Domain;
using FluentAssertions;

namespace Citadel.Modules.ProjectMgmt.Tests;

public class ProjectPipelineTests
{
    [Fact]
    public void PhasePipelineEngine_ShouldSurfaceOnlyFirstSequentialAndAllAsyncTasksInActivePhase()
    {
        var p1 = new ProjectPhase("ph-1", "prj-1", "Phase 1: Core", OrderIndex: 1);
        var p2 = new ProjectPhase("ph-2", "prj-1", "Phase 2: Polish", OrderIndex: 2);

        var t1 = new ProjectTask("t1", "ph-1", "Design DB", false, ProjectExecutionMode.Sequential, 1);
        var t2 = new ProjectTask("t2", "ph-1", "Write API", false, ProjectExecutionMode.Sequential, 2);
        var t3 = new ProjectTask("t3", "ph-1", "Add README", false, ProjectExecutionMode.Async, 3);
        var t4 = new ProjectTask("t4", "ph-2", "Ship v1", false, ProjectExecutionMode.Sequential, 1);

        var active = PhasePipelineEngine.GetActivePhase([p2, p1], [t1, t2, t3, t4]);
        active!.Id.Should().Be("ph-1");

        var unblocked = PhasePipelineEngine.GetUnblockedTasks("ph-1", [t1, t2, t3, t4]);
        unblocked.Select(t => t.Id).Should().Equal("t1", "t3");

        // Completing t1 unblocks t2
        var t1Done = t1 with { IsCompleted = true };
        var unblockedAfter = PhasePipelineEngine.GetUnblockedTasks("ph-1", [t1Done, t2, t3, t4]);
        unblockedAfter.Select(t => t.Id).Should().Equal("t2", "t3");

        // Completing all of ph-1 advances active phase to ph-2
        var allPh1Done = new[]
        {
            t1Done,
            t2 with { IsCompleted = true },
            t3 with { IsCompleted = true },
            t4
        };
        PhasePipelineEngine.GetActivePhase([p1, p2], allPh1Done)!.Id.Should().Be("ph-2");
    }

    [Fact]
    public void ProjectQuickCaptureParser_ShouldParseAsyncPrioritySkillAndTags()
    {
        var parsed = ProjectQuickCaptureParser.Parse(
            new IngestItemDto("Write unit tests !high ~async +Coding #testing", "project-mgmt"));

        parsed.Title.Should().Be("Write unit tests");
        parsed.Priority.Should().Be(TaskPriority.High);
        parsed.ExecutionMode.Should().Be(ProjectExecutionMode.Async);
        parsed.SkillName.Should().Be("Coding");
        parsed.Tags.Should().Equal("testing");
    }
}
