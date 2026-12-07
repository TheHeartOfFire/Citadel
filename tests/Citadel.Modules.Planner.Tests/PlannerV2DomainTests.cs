using Citadel.Contracts.Enums;
using Citadel.Modules.Planner.Domain;
using FluentAssertions;

namespace Citadel.Modules.Planner.Tests;

public class PlannerV2DomainTests
{
    [Fact]
    public void ProjectRotationEngine_ShouldRotateProjects_AndLetApproachingDeadlineElbowToTop()
    {
        var now = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

        var p1 = new ProjectTrack("p1", "Citadel Hub", RotationOrder: 1, LastFocusedUtc: now.AddDays(-1));
        var p2 = new ProjectTrack("p2", "Cookbook App", RotationOrder: 2, LastFocusedUtc: now.AddDays(-7));
        var p3 = new ProjectTrack("p3", "Tax Prep", RotationOrder: 3, LastFocusedUtc: now.AddDays(-2),
            HardDeadlineUtc: now.AddDays(5), DeadlineLeadDays: 10);

        // Without p3's urgent deadline, p2 (least recently focused) should be up next
        var normalDecision = ProjectRotationEngine.SelectFocus([p1, p2], now);
        normalDecision.ActiveProject!.Id.Should().Be("p2");
        normalDecision.IsDeadlineOverride.Should().BeFalse();

        // With p3's approaching hard deadline, p3 elbows its way to the top
        var urgentDecision = ProjectRotationEngine.SelectFocus([p1, p2, p3], now);
        urgentDecision.ActiveProject!.Id.Should().Be("p3");
        urgentDecision.IsDeadlineOverride.Should().BeTrue();
    }

    [Fact]
    public void SequentialScheduleShifter_ShouldShiftDownstreamDatesByActualCompletionDelta()
    {
        var plannedA = new DateTimeOffset(2026, 12, 5, 17, 0, 0, TimeSpan.Zero);
        var plannedB = new DateTimeOffset(2026, 12, 8, 17, 0, 0, TimeSpan.Zero);
        var plannedC = new DateTimeOffset(2026, 12, 12, 17, 0, 0, TimeSpan.Zero);

        var tA = new PlannerTask("a", "Phase 1A", true, DueUtc: plannedA, CompletedUtc: plannedA.AddDays(2));
        var tB = new PlannerTask("b", "Phase 1B", false, DueUtc: plannedB, BlockedByTaskId: "a");
        var tC = new PlannerTask("c", "Phase 1C", false, DueUtc: plannedC, BlockedByTaskId: "b");
        var unrelated = new PlannerTask("x", "Unrelated", false, DueUtc: plannedB);

        var shifted = SequentialScheduleShifter.ShiftDownstream([tA, tB, tC, unrelated], tA);

        shifted.Single(t => t.Id == "b").DueUtc.Should().Be(plannedB.AddDays(2));
        shifted.Single(t => t.Id == "c").DueUtc.Should().Be(plannedC.AddDays(2));
        shifted.Single(t => t.Id == "x").DueUtc.Should().Be(plannedB);
    }

    [Fact]
    public void TimeBlockRecurrence_Weekdays_ShouldProjectMondayToFridayAndSkipWeekends()
    {
        // 2026-12-07 is a Monday
        var mondayStart = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        var workBlock = new TimeBlock(
            "blk-work",
            "Work",
            mondayStart,
            mondayStart.AddHours(8),
            BandwidthMode.Elastic,
            Recurrence: RecurrencePattern.Weekdays);

        var weekStart = new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);
        var weekEnd = weekStart.AddDays(7); // Mon..Sun

        var occurrences = workBlock.ExpandOccurrences(weekStart, weekEnd);

        occurrences.Should().HaveCount(5);
        occurrences.Select(o => o.StartUtc.DayOfWeek).Should().NotContain([DayOfWeek.Saturday, DayOfWeek.Sunday]);
    }
}
