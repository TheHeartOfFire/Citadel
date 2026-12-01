using Citadel.Hub.Core.Models;
using FluentAssertions;

namespace Citadel.Hub.Core.Tests;

public class NorthStarProfileTests
{
    [Fact]
    public void CreateDefault_ShouldInitializeEmptyCollectionsAndNonEmptyId()
    {
        var profile = NorthStarProfile.CreateDefault();

        profile.Id.Should().NotBe(Guid.Empty);
        profile.DisplayName.Should().NotBeNullOrWhiteSpace();
        profile.CoreValues.Should().BeEmpty();
        profile.LongTermGoals.Should().BeEmpty();
        profile.WeeklyIntentions.Should().BeEmpty();
        profile.DailyFocus.Should().BeNull();
    }

    [Fact]
    public void WithDailyFocus_ShouldTrimAndNormalizeBlankToNull()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var profile = NorthStarProfile.CreateDefault();

        var focused = profile.WithDailyFocus("  Ship Hub Core  ", now);
        focused.DailyFocus.Should().Be("Ship Hub Core");
        focused.UpdatedUtc.Should().Be(now);

        var cleared = focused.WithDailyFocus("   ", now.AddMinutes(5));
        cleared.DailyFocus.Should().BeNull();
        cleared.UpdatedUtc.Should().Be(now.AddMinutes(5));
    }

    [Fact]
    public void WithWeeklyIntentions_ShouldTrimDeduplicateAndIgnoreBlanks()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var profile = NorthStarProfile.CreateDefault();

        var updated = profile.WithWeeklyIntentions(
            ["  Finish Phase 1 ", "", "Review Obsidian notes", "finish phase 1", "   "],
            now);

        updated.WeeklyIntentions.Should().Equal("Finish Phase 1", "Review Obsidian notes");
        updated.UpdatedUtc.Should().Be(now);
    }

    [Fact]
    public void WithCoreValues_And_WithLongTermGoals_ShouldNormalizeCollections()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var profile = NorthStarProfile.CreateDefault()
            .WithCoreValues([" Clarity ", "clarity", "Consistency"], now)
            .WithLongTermGoals([" Ship Citadel v1.0 ", ""], now);

        profile.CoreValues.Should().Equal("Clarity", "Consistency");
        profile.LongTermGoals.Should().Equal("Ship Citadel v1.0");
    }
}
