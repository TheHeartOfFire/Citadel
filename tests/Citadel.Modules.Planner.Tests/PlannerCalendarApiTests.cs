using System.Net;
using System.Net.Http.Json;
using Citadel.Contracts.Conventions;
using Citadel.Modules.Planner.Domain;
using FluentAssertions;

namespace Citadel.Modules.Planner.Tests;

public sealed class PlannerCalendarApiTests : IClassFixture<PlannerApiTests.TestFactory>
{
    private readonly HttpClient _client;

    public PlannerCalendarApiTests(PlannerApiTests.TestFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Dashboard_And_Blocks_Crud_ShouldWorkWithoutPageReloads()
    {
        var start = new DateTimeOffset(2026, 12, 7, 14, 0, 0, TimeSpan.Zero);
        var createResp = await _client.PostAsJsonAsync(
            "/api/planner/blocks",
            new { Title = "Evening Chores", StartUtc = start, EndUtc = start.AddHours(1), Bandwidth = BandwidthMode.Focused },
            CitadelJsonOptions.Default);

        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<TimeBlock>(CitadelJsonOptions.Default);
        created.Should().NotBeNull();
        created!.Title.Should().Be("Evening Chores");

        var dash = await _client.GetFromJsonAsync<PlannerDashboardDto>("/api/planner/dashboard?date=2026-12-07", CitadelJsonOptions.Default);
        dash.Should().NotBeNull();
        dash!.Blocks.Should().Contain(b => b.Id == created.Id);

        var updateResp = await _client.PutAsJsonAsync(
            $"/api/planner/blocks/{created.Id}",
            new { Title = "Work Block", StartUtc = start, EndUtc = start.AddHours(4), Bandwidth = BandwidthMode.Elastic, Recurrence = RecurrencePattern.Weekdays },
            CitadelJsonOptions.Default);
        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await updateResp.Content.ReadFromJsonAsync<TimeBlock>(CitadelJsonOptions.Default);
        updated!.Title.Should().Be("Work Block");
        updated.Bandwidth.Should().Be(BandwidthMode.Elastic);
        updated.Recurrence.Should().Be(RecurrencePattern.Weekdays);

        var deleteResp = await _client.DeleteAsync($"/api/planner/blocks/{created.Id}");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var missingDelete = await _client.DeleteAsync($"/api/planner/blocks/{created.Id}");
        missingDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed record PlannerDashboardDto(IReadOnlyList<TimeBlock> Blocks);
}
