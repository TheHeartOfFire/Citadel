using Citadel.Contracts.Conventions;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Core.Services;
using Citadel.Hub.Infrastructure.Http;
using Citadel.Hub.Infrastructure.Persistence;
using Citadel.Hub.Infrastructure.Security;
using Citadel.Hub.Server.Hubs;
using Citadel.Hub.Server.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "Citadel");
var defaultDbPath = Path.Combine(appDataDir, "citadel.db");

builder.Services.ConfigureHttpJsonOptions(options =>
    CitadelJsonOptions.ApplyTo(options.SerializerOptions));

builder.Services.AddOpenApi();
builder.Services.AddSignalR();

builder.Services.AddDbContext<CitadelDbContext>(options =>
    options.UseSqlite($"Data Source={defaultDbPath}"));

builder.Services.AddHttpClient<IModuleClient, HttpModuleClient>();
builder.Services.AddScoped<IModuleRegistry, SqliteModuleRegistry>();
builder.Services.AddScoped<INorthStarStore, SqliteNorthStarStore>();
builder.Services.AddScoped<IHubAggregator, HubAggregator>();
builder.Services.AddScoped<IIngestRouter, IngestRouter>();
builder.Services.AddScoped<IEventRouter, EventRouter>();
builder.Services.AddSingleton<IAiTrustPolicyEvaluator, AiTrustPolicyEvaluator>();
builder.Services.AddSingleton<ISecretStore>(_ => new DpapiSecretStore());

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CitadelDbContext>();
    var dataSource = db.Database.GetDbConnection().DataSource;
    await SqliteDatabaseInitializer.InitializeAsync(db, string.IsNullOrWhiteSpace(dataSource) ? null : dataSource);
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers[CitadelHeaders.CorrelationId].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId))
    {
        correlationId = Guid.NewGuid().ToString("N");
    }

    context.Items[CitadelHeaders.CorrelationId] = correlationId;
    context.Response.Headers[CitadelHeaders.CorrelationId] = correlationId;
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

static string GetCorrelationId(HttpContext ctx) =>
    ctx.Items[CitadelHeaders.CorrelationId]?.ToString() ?? Guid.NewGuid().ToString("N");

app.MapGet("/health", () =>
    Results.Ok(new { status = "Healthy", timestampUtc = DateTimeOffset.UtcNow }));

app.MapGet("/api/north-star", async (INorthStarStore store, CancellationToken ct) =>
    Results.Ok(await store.GetAsync(ct)));

app.MapPut("/api/north-star", async (NorthStarProfile profile, INorthStarStore store, CancellationToken ct) =>
{
    await store.SaveAsync(profile, ct);
    return Results.Ok(profile);
});

app.MapGet("/api/modules", async (IModuleRegistry registry, CancellationToken ct) =>
    Results.Ok(await registry.GetAllAsync(ct)));

app.MapGet("/api/pages", async (HttpContext ctx, IModuleRegistry registry, HttpClient http, CancellationToken ct) =>
{
    var discoveryDir = Path.Combine(appDataDir, "discovery");
    var liveUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    if (Directory.Exists(discoveryDir))
    {
        foreach (var file in Directory.EnumerateFiles(discoveryDir, "*.json"))
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                if (doc.RootElement.TryGetProperty("moduleId", out var idProp)
                    && doc.RootElement.TryGetProperty("manifestUrl", out var urlProp))
                {
                    var id = idProp.GetString();
                    var url = urlProp.GetString();
                    if (!string.IsNullOrWhiteSpace(id) && Uri.TryCreate(url, UriKind.Absolute, out var uri))
                    {
                        var baseAuthority = uri.GetLeftPart(UriPartial.Authority);
                        liveUrls[id] = baseAuthority;
                    }
                }
            }
            catch
            {
                // Ignore malformed or concurrently rewritten heartbeat files.
            }
        }
    }

    var registered = (await registry.GetAllAsync(ct)).ToList();
    var registeredIds = registered.Select(r => r.ModuleId).ToHashSet(StringComparer.OrdinalIgnoreCase);

    foreach (var (id, baseAuthority) in liveUrls)
    {
        if (registeredIds.Contains(id))
        {
            continue;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            var manifest = await http.GetFromJsonAsync<ModuleManifest>($"{baseAuthority}/citadel/manifest", CitadelJsonOptions.Default, cts.Token);
            if (manifest is not null)
            {
                var reg = await registry.RegisterAsync(new Uri(baseAuthority), manifest, ct);
                registered.Add(reg);
                registeredIds.Add(id);
            }
        }
        catch
        {
            // Ignore unreachable or starting spokes.
        }
    }

    var hubBaseUrl = ctx.Request.Host.HasValue
        ? $"{ctx.Request.Scheme}://{ctx.Request.Host}"
        : "http://localhost:55470";

    var pages = new List<PageManifestEntry>
    {
        new(
            "hub",
            "Citadel Hub",
            "/citadel",
            hubBaseUrl,
            $"{hubBaseUrl}/",
            null,
            $"{hubBaseUrl}/api/pages",
            $"{hubBaseUrl}/health",
            true)
    };

    pages.AddRange(registered.Select(m =>
    {
        var baseUrl = (liveUrls.TryGetValue(m.ModuleId, out var live) ? live : m.BaseAddress.ToString()).TrimEnd('/');
        var pageUrl = string.IsNullOrWhiteSpace(m.Manifest.LaunchUrl) ? $"{baseUrl}/" : m.Manifest.LaunchUrl;
        var sidebarUrl = string.IsNullOrWhiteSpace(m.Manifest.SidebarUrl)
            ? null
            : (m.Manifest.SidebarUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? m.Manifest.SidebarUrl
                : $"{baseUrl}/{m.Manifest.SidebarUrl.TrimStart('/')}");

        return new PageManifestEntry(
            m.ModuleId,
            m.Manifest.Name,
            $"/citadel/{m.ModuleId}",
            baseUrl,
            pageUrl,
            sidebarUrl,
            $"{baseUrl}/citadel/manifest",
            $"{baseUrl}/citadel/health",
            liveUrls.ContainsKey(m.ModuleId) || m.IsEnabled);
    }));

    return Results.Ok(new { Ecosystem = "Citadel", GeneratedUtc = DateTimeOffset.UtcNow, Pages = pages });
});

app.MapPost("/api/modules/register", async (
    RegisterModuleRequest request,
    IModuleRegistry registry,
    IHubContext<CitadelUpdatesHub> hub,
    CancellationToken ct) =>
{
    var reg = await registry.RegisterAsync(request.BaseAddress, request.Manifest, ct);
    await hub.Clients.All.SendAsync("ModulesChanged", reg.ModuleId, ct);
    return Results.Ok(reg);
});

app.MapGet("/api/calendar", async (
    DateTimeOffset? from,
    DateTimeOffset? to,
    IHubAggregator aggregator,
    HttpContext ctx,
    CancellationToken ct) =>
{
    var start = from ?? DateTimeOffset.UtcNow.Date;
    var end = to ?? start.AddDays(7);
    return Results.Ok(await aggregator.GetCalendarEventsAsync(start, end, GetCorrelationId(ctx), ct));
});

app.MapGet("/api/tasks", async (IHubAggregator aggregator, HttpContext ctx, CancellationToken ct) =>
    Results.Ok(await aggregator.GetTasksAsync(GetCorrelationId(ctx), ct)));

app.MapPost("/api/tasks/{moduleId}/{taskId}/toggle", async (
    string moduleId,
    string taskId,
    IHubAggregator aggregator,
    IHubContext<CitadelUpdatesHub> hub,
    HttpContext ctx,
    CancellationToken ct) =>
{
    var updated = await aggregator.ToggleTaskAsync(moduleId, taskId, GetCorrelationId(ctx), ct);
    if (updated is null)
    {
        return Results.NotFound();
    }

    await hub.Clients.All.SendAsync("TaskToggled", updated, ct);
    return Results.Ok(updated);
});

app.MapGet("/api/metrics", async (IHubAggregator aggregator, HttpContext ctx, CancellationToken ct) =>
    Results.Ok(await aggregator.GetMetricsAsync(GetCorrelationId(ctx), ct)));

app.MapPost("/api/ingest", async (
    IngestItemDto item,
    IIngestRouter router,
    HttpContext ctx,
    CancellationToken ct) =>
{
    var result = await router.RouteAsync(item, GetCorrelationId(ctx), ct);
    return result.Succeeded ? Results.Ok(result) : Results.BadRequest(result);
});

app.MapPost("/api/events", async (
    CitadelEventEnvelope envelope,
    IEventRouter router,
    IHubContext<CitadelUpdatesHub> hub,
    CancellationToken ct) =>
{
    var result = await router.PublishAsync(envelope, ct);
    if (!result.WasDuplicate)
    {
        await hub.Clients.All.SendAsync("EventPublished", envelope, ct);
    }

    return Results.Ok(result);
});

app.MapHub<CitadelUpdatesHub>("/hubs/citadel");

app.Run();

/// <summary>
/// Entry point marker for integration testing via <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program;
