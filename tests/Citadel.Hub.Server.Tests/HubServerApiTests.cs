using System.Net;
using System.Net.Http.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Citadel.Hub.Server.Tests;

public sealed class HubServerApiTests : IClassFixture<HubServerApiTests.TestFactory>
{
    private readonly HttpClient _client;

    public HubServerApiTests(TestFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ShouldReturnOk_AndEchoCorrelationIdHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add(CitadelHeaders.CorrelationId, "corr-srv-1");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues(CitadelHeaders.CorrelationId).Should().ContainSingle("corr-srv-1");
    }

    [Fact]
    public async Task NorthStar_GetAndPut_ShouldPersistProfile()
    {
        var now = DateTimeOffset.UtcNow;
        var profile = NorthStarProfile.CreateDefault("Heartfire", now)
            .WithDailyFocus("Ship Citadel.Hub.Server", now);

        var putResponse = await _client.PutAsJsonAsync("/api/north-star", profile, CitadelJsonOptions.Default);
        putResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var loaded = await _client.GetFromJsonAsync<NorthStarProfile>("/api/north-star", CitadelJsonOptions.Default);
        loaded.Should().NotBeNull();
        loaded!.DisplayName.Should().Be("Heartfire");
        loaded.DailyFocus.Should().Be("Ship Citadel.Hub.Server");
    }

    [Fact]
    public async Task RegisterModule_ThenGetTasksAndMetrics_ShouldAggregateFromModule()
    {
        var manifest = new ModuleManifest(
            "sample",
            "Sample",
            "0.1.0",
            "Sample module",
            "http://localhost:5190",
            [ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest]);

        var registerResponse = await _client.PostAsJsonAsync(
            "/api/modules/register",
            new { BaseAddress = "http://localhost:5190", Manifest = manifest },
            CitadelJsonOptions.Default);

        registerResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var tasks = await _client.GetFromJsonAsync<AggregatedResult<CompiledTaskDto>>("/api/tasks", CitadelJsonOptions.Default);
        tasks.Should().NotBeNull();
        tasks!.Items.Should().ContainSingle(t => t.Id == "srv-task-1");

        var metrics = await _client.GetFromJsonAsync<AggregatedResult<MetricCardDto>>("/api/metrics", CitadelJsonOptions.Default);
        metrics.Should().NotBeNull();
        metrics!.Items.Should().ContainSingle(m => m.Id == "srv-metric-1");

        var pagesJson = await _client.GetStringAsync("/api/pages");
        pagesJson.Should().Contain("\"moduleId\":\"hub\"");
        pagesJson.Should().Contain("\"aliasPath\":\"/citadel\"");
        pagesJson.Should().Contain("\"moduleId\":\"sample\"");
        pagesJson.Should().Contain("\"name\":\"Sample\"");
        pagesJson.Should().Contain("\"aliasPath\":\"/citadel/sample\"");
        pagesJson.Should().Contain("http://localhost:5190");

        var homeHtml = await _client.GetStringAsync("/");
        homeHtml.Should().Contain("Citadel Hub");

        var ingestResponse = await _client.PostAsJsonAsync(
            "/api/ingest",
            new IngestItemDto("Test quick capture", "sample", TaskPriority.High),
            CitadelJsonOptions.Default);
        ingestResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OpenApiDocument_ShouldBeExposed()
    {
        var response = await _client.GetAsync("/openapi/v1.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public sealed class TestFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-srv-{Guid.NewGuid():N}");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            Directory.CreateDirectory(_tempDir);
            var dbPath = Path.Combine(_tempDir, "citadel-test.db");

            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<CitadelDbContext>>();
                services.RemoveAll<CitadelDbContext>();
                services.AddDbContext<CitadelDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));

                services.RemoveAll<IModuleClient>();
                services.AddSingleton<IModuleClient, FakeModuleClient>();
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

    private sealed class FakeModuleClient : IModuleClient
    {
        public Task<ModuleHealthDto> GetHealthAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModuleHealthDto(module.ModuleId, "Healthy", DateTimeOffset.UtcNow));

        public Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(ModuleRegistration module, DateTimeOffset fromUtc, DateTimeOffset toUtc, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CalendarEventDto>>([]);

        public Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CompiledTaskDto>>([new CompiledTaskDto("srv-task-1", module.ModuleId, "Server Task", false)]);

        public Task<CompiledTaskDto?> ToggleTaskAsync(ModuleRegistration module, string taskId, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CompiledTaskDto?>(new CompiledTaskDto(taskId, module.ModuleId, "Server Task", true));

        public Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MetricCardDto>>([new MetricCardDto("srv-metric-1", module.ModuleId, "Status", "OK")]);

        public Task<bool> SendIngestAsync(ModuleRegistration module, IngestItemDto item, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> PublishEventAsync(ModuleRegistration module, CitadelEventEnvelope envelope, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<SidebarPanelDto?> GetSidebarPanelAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SidebarPanelDto?>(null);

        public Task<bool> InvokeSidebarActionAsync(ModuleRegistration module, string method, string actionPath, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
