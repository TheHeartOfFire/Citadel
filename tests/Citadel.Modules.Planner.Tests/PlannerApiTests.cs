using System.Net;
using System.Net.Http.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Planner.Data;
using Citadel.Modules.Planner.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Citadel.Modules.Planner.Tests;

public sealed class PlannerApiTests : IClassFixture<PlannerApiTests.TestFactory>
{
    private readonly HttpClient _client;

    public PlannerApiTests(TestFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Manifest_Ingest_Tasks_Metrics_History_And_Sidebar_ShouldWorkEndToEnd()
    {
        var manifest = await _client.GetFromJsonAsync<ModuleManifest>("/citadel/manifest", CitadelJsonOptions.Default);
        manifest.Should().NotBeNull();
        manifest!.Id.Should().Be("planner");
        manifest.SidebarUrl.Should().Be("/citadel/sidebar");

        var ingestResp = await _client.PostAsJsonAsync(
            "/citadel/ingest",
            new IngestItemDto("Practice piano !high @today +Music", "planner"),
            CitadelJsonOptions.Default);
        ingestResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var created = await ingestResp.Content.ReadFromJsonAsync<CompiledTaskDto>(CitadelJsonOptions.Default);
        created.Should().NotBeNull();
        created!.Title.Should().Be("Practice piano");
        created.Priority.Should().Be(TaskPriority.High);

        var toggleResp = await _client.PostAsync($"/citadel/tasks/{created.Id}/toggle", null);
        toggleResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var history = await _client.GetFromJsonAsync<PlannerHistorySummary>("/citadel/history", CitadelJsonOptions.Default);
        history.Should().NotBeNull();
        history!.CompletedCount.Should().BeGreaterThanOrEqualTo(1);
        history.Skills.Should().Contain(s => s.Name == "Music" && s.TotalXp >= 50);

        var sidebarResp = await _client.GetAsync("/citadel/sidebar");
        sidebarResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await sidebarResp.Content.ReadAsStringAsync()).Should().Contain("Citadel Planner");

        var nativeSidebar = await _client.GetFromJsonAsync<SidebarPanelDto>("/citadel/sidebar/ui", CitadelJsonOptions.Default);
        nativeSidebar.Should().NotBeNull();
        nativeSidebar!.ModuleId.Should().Be("planner");
        nativeSidebar.Widgets.Should().Contain(w => w.Kind == SidebarWidgetKind.Metric);
    }

    [Fact]
    public async Task UiAddTimeBlock_ShouldAppearInCitadelCalendar()
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["title"] = "Work (Elastic)",
            ["startTime"] = "09:00",
            ["durationMinutes"] = "120",
            ["bandwidth"] = "Elastic",
            ["returnTo"] = "/"
        });

        var postResp = await _client.PostAsync("/ui/blocks/add", form);
        postResp.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Found, HttpStatusCode.Redirect);

        var from = DateTimeOffset.UtcNow.Date.AddDays(-1);
        var to = from.AddDays(3);
        var events = await _client.GetFromJsonAsync<CalendarEventDto[]>(
            $"/citadel/calendar?from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}",
            CitadelJsonOptions.Default);

        events.Should().NotBeNull();
        events!.Should().Contain(e => e.Title == "Work (Elastic)" && e.Category == "Elastic");
    }

    public sealed class TestFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-pln-api-{Guid.NewGuid():N}");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            Directory.CreateDirectory(_tempDir);
            var dbPath = Path.Combine(_tempDir, "planner-test.db");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<PlannerDbContext>>();
                services.RemoveAll<PlannerDbContext>();
                services.AddDbContext<PlannerDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
    }
}
