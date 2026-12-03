using Citadel.Contracts.Enums;
using Citadel.Modules.Planner.Domain;
using FluentAssertions;

namespace Citadel.Modules.Planner.Tests;

public class PlannerDomainTests
{
    [Fact]
    public void RadarFilter_ShouldHideBlockedAndOutOfWindowTasks_AndSurfaceLowHangingFruit()
    {
        var now = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

        var t1 = new PlannerTask("t1", "Pay Electric Bill", false, TaskPriority.High, IntentionScope.Weekly,
            DueUtc: now.AddDays(20), RadarLeadDays: 5); // 20 days away, 5-day lead -> NOT on radar yet

        var t2 = new PlannerTask("t2", "Water Plants", false, TaskPriority.Low, IntentionScope.Daily,
            Impact: TaskImpact.LowImpact); // Unscheduled low-hanging fruit -> ON radar

        var t3 = new PlannerTask("t3", "Step 1: Design Schema", false, TaskPriority.Normal, IntentionScope.Weekly,
            Impact: TaskImpact.Focused);

        var t4 = new PlannerTask("t4", "Step 2: Write Migration", false, TaskPriority.Normal, IntentionScope.Weekly,
            Impact: TaskImpact.LowImpact, BlockedByTaskId: "t3"); // Blocked by t3 -> HIDDEN

        var radar = RadarFilter.GetActiveRadar([t1, t2, t3, t4], now);
        radar.Select(t => t.Id).Should().Equal("t2", "t3");

        var fruit = RadarFilter.GetLowHangingFruit([t1, t2, t3, t4], now);
        fruit.Select(t => t.Id).Should().Equal("t2");

        // Completing t3 unblocks t4!
        var t3Done = t3 with { IsCompleted = true, CompletedUtc = now };
        var fruitAfter = RadarFilter.GetLowHangingFruit([t1, t2, t3Done, t4], now);
        fruitAfter.Select(t => t.Id).Should().Equal("t2", "t4");
    }

    [Fact]
    public void XpCalculator_And_SkillProgress_ShouldScaleWithPriorityAndLevelUp()
    {
        var xp = XpCalculator.CalculateTaskXp(TaskPriority.High, streakDays: 3);
        xp.Should().Be(65); // 50 + 3*5

        var skill = new SkillProgress("Coding", 0);
        skill.Level.Should().Be(1);

        var leveled = skill.AddXp(65);
        leveled.TotalXp.Should().Be(65);
        leveled.Level.Should().Be(2);
    }

    [Fact]
    public void Habit_RecordCheckIn_ShouldIncrementConsecutiveDaysAndResetOnGap()
    {
        var day1 = new DateOnly(2026, 12, 1);
        var habit = new Habit("h1", "Morning Stretch", "Fitness");

        habit = habit.RecordCheckIn(day1);
        habit.CurrentStreak.Should().Be(1);
        habit.BestStreak.Should().Be(1);

        habit = habit.RecordCheckIn(day1.AddDays(1));
        habit.CurrentStreak.Should().Be(2);
        habit.BestStreak.Should().Be(2);

        // Skipped a day -> streak resets to 1, BestStreak stays 2
        habit = habit.RecordCheckIn(day1.AddDays(3));
        habit.CurrentStreak.Should().Be(1);
        habit.BestStreak.Should().Be(2);
    }
}
