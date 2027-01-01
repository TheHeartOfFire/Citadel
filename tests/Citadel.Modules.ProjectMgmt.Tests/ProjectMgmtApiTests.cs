using System.Net;
using System.Net.Http.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.ProjectMgmt.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Citadel.Modules.ProjectMgmt.Tests;

public sealed class ProjectMgmtApiTests : IClassFixture<ProjectMgmtApiTests.TestFactory>
{
    private readonly HttpClient _client;

    public ProjectMgmtApiTests(TestFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Manifest_Ingest_Tasks_Metrics_And_NativeSidebar_ShouldWorkEndToEnd()
    {
        var manifest = await _client.GetFromJsonAsync<ModuleManifest>("/citadel/manifest", CitadelJsonOptions.Default);
        manifest.Should().NotBeNull();
        manifest!.Id.Should().Be("project-mgmt");

        var ingestResp = await _client.PostAsJsonAsync(
            "/citadel/ingest",
            new IngestItemDto("Draft Phase 1 spec !high ~async +Architecture", "project-mgmt"),
            CitadelJsonOptions.Default);
        ingestResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var tasks = await _client.GetFromJsonAsync<CompiledTaskDto[]>("/citadel/tasks", CitadelJsonOptions.Default);
        tasks.Should().NotBeNull();
        tasks!.Should().Contain(t => t.Title.Contains("Draft Phase 1 spec") && t.Tags!.Contains("low-hanging-fruit"));

        var metrics = await _client.GetFromJsonAsync<MetricCardDto[]>("/citadel/metrics", CitadelJsonOptions.Default);
        metrics.Should().NotBeNull();
        metrics!.Should().Contain(m => m.Id == "pm-active-projects" && m.Value == "1");

        var sidebar = await _client.GetFromJsonAsync<SidebarPanelDto>("/citadel/sidebar/ui", CitadelJsonOptions.Default);
        sidebar.Should().NotBeNull();
        sidebar!.Widgets.Should().Contain(w => w.Kind == SidebarWidgetKind.ToggleItem);
    }

    public sealed class TestFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-pm-api-{Guid.NewGuid():N}");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            Directory.CreateDirectory(_tempDir);
            var dbPath = Path.Combine(_tempDir, "pm-test.db");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ProjectMgmtDbContext>>();
                services.RemoveAll<ProjectMgmtDbContext>();
                services.AddDbContext<ProjectMgmtDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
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
