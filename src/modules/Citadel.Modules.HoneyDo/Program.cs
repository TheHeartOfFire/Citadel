using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.HoneyDo.Data;
using Citadel.Modules.HoneyDo.Services;
using Citadel.Modules.Sdk;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel");
var dbPath = Path.Combine(appDataDir, "honey-do.db");

builder.Services.AddCitadelModuleDefaults();
builder.Services.AddDbContext<HoneyDoDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<HoneyDoService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<HoneyDoDbContext>();
    var dir = Path.GetDirectoryName(db.Database.GetDbConnection().DataSource);
    if (!string.IsNullOrWhiteSpace(dir))
    {
        Directory.CreateDirectory(dir);
    }

    await db.Database.EnsureCreatedAsync();
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCitadelSpoke(new ModuleManifest(
    Id: HoneyDoService.ModuleId,
    Name: "Citadel Honey-Do",
    Version: "0.1.0",
    Description: "Shared household chores syncing with Planner and RPG skill XP.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/tasks", async (HoneyDoService hd, CancellationToken ct) =>
    Results.Ok(await hd.GetCitadelTasksAsync(ct)));

app.MapPost("/citadel/tasks/{id}/toggle", async (
    string id,
    HoneyDoService hd,
    ISpokeDispatcher dispatcher,
    HttpContext ctx,
    CancellationToken ct) =>
{
    var cid = ctx.Request.Headers[CitadelHeaders.CorrelationId].FirstOrDefault();
    var outcome = await hd.ToggleChoreAsync(id, cid, ct);
    if (outcome is null)
    {
        return Results.NotFound();
    }

    await dispatcher.PublishEventsAsync(outcome.EmittedEvents, ct);
    var c = outcome.Chore;
    var label = string.IsNullOrWhiteSpace(c.Area) ? c.Title : $"[{c.Area}] {c.Title}";
    return Results.Ok(new CompiledTaskDto(c.Id, HoneyDoService.ModuleId, label, c.IsCompleted, c.Priority, IntentionScope.Daily, c.DueUtc, c.Tags));
});

app.MapGet("/citadel/metrics", async (HoneyDoService hd, CancellationToken ct) =>
    Results.Ok(await hd.GetMetricCardsAsync(ct)));

app.MapPost("/citadel/ingest", async (IngestItemDto item, HoneyDoService hd, CancellationToken ct) =>
{
    var created = await hd.IngestAsync(item, ct);
    var label = string.IsNullOrWhiteSpace(created.Area) ? created.Title : $"[{created.Area}] {created.Title}";
    return Results.Created($"/citadel/tasks/{created.Id}", new CompiledTaskDto(created.Id, HoneyDoService.ModuleId, label, created.IsCompleted, created.Priority, IntentionScope.Daily, created.DueUtc, created.Tags));
});

app.MapPost("/citadel/events", async (CitadelEventEnvelope envelope, HoneyDoService hd, CancellationToken ct) =>
{
    var applied = await hd.HandleExternalEventAsync(envelope, ct);
    return Results.Accepted(value: new { received = envelope.EventId, envelope.EventType, applied });
});

app.MapGet("/citadel/sidebar/ui", async (HoneyDoService hd, CancellationToken ct) =>
{
    var metrics = await hd.GetMetricCardsAsync(ct);
    var chores = (await hd.GetChoresAsync(ct)).Where(c => !c.IsCompleted).Take(6).ToArray();

    var widgets = new List<SidebarWidgetDto>();
    foreach (var m in metrics)
    {
        widgets.Add(new SidebarWidgetDto(m.Id, SidebarWidgetKind.Metric, m.Label, m.Value));
    }

    widgets.Add(new SidebarWidgetDto("hd-h-open", SidebarWidgetKind.Heading, $"Household Chores ({chores.Length})"));
    if (chores.Length == 0)
    {
        widgets.Add(new SidebarWidgetDto("hd-empty", SidebarWidgetKind.Text, "All caught up!"));
    }
    else
    {
        foreach (var c in chores)
        {
            var label = string.IsNullOrWhiteSpace(c.Area) ? c.Title : $"[{c.Area}] {c.Title}";
            widgets.Add(new SidebarWidgetDto(
                $"hd-{c.Id}",
                SidebarWidgetKind.ToggleItem,
                label,
                ActionMethod: "POST",
                ActionPath: $"/citadel/tasks/{c.Id}/toggle",
                IsChecked: c.IsCompleted));
        }
    }

    return Results.Ok(new SidebarPanelDto(HoneyDoService.ModuleId, "Citadel Honey-Do", widgets));
});

app.MapGet("/citadel/sidebar", async (HoneyDoService hd, CancellationToken ct) =>
{
    var chores = (await hd.GetChoresAsync(ct)).Where(c => !c.IsCompleted).Take(8).ToArray();
    var items = chores.Length == 0
        ? "<li>All caught up!</li>"
        : string.Join("", chores.Select(c => $"<li>{System.Net.WebUtility.HtmlEncode(c.Title)}</li>"));
    return Results.Content(
        $"<html><body style='background:#050510;color:#E6F1FF;font-family:Inter,sans-serif;padding:16px;'><h3 style='color:#38BDF8;margin-top:0;'>Citadel Honey-Do</h3><ul>{items}</ul></body></html>",
        "text/html");
});

app.MapGet("/api/honeydo/dashboard", async (HoneyDoService hd, CancellationToken ct) =>
{
    var chores = await hd.GetChoresAsync(ct);
    var metrics = await hd.GetMetricCardsAsync(ct);
    return Results.Ok(new { Metrics = metrics, Chores = chores });
});

app.MapPost("/api/honeydo/chores", async (SaveChoreRequest req, HoneyDoService hd, CancellationToken ct) =>
{
    var created = await hd.CreateChoreAsync(
        req.Title,
        req.RequestedBy,
        req.Area,
        req.Priority,
        req.IsLowImpact,
        req.RecurrenceDays,
        req.DueUtc,
        req.SkillName,
        req.Tags,
        ct);
    return Results.Created($"/api/honeydo/chores/{created.Id}", created);
});

app.MapPut("/api/honeydo/chores/{id}", async (string id, SaveChoreRequest req, HoneyDoService hd, CancellationToken ct) =>
{
    var updated = await hd.UpdateChoreAsync(
        id,
        req.Title,
        req.RequestedBy,
        req.Area,
        req.Priority,
        req.IsLowImpact,
        req.RecurrenceDays,
        req.DueUtc,
        ct);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapDelete("/api/honeydo/chores/{id}", async (string id, HoneyDoService hd, CancellationToken ct) =>
    await hd.DeleteChoreAsync(id, ct) ? Results.NoContent() : Results.NotFound());

app.MapPost("/api/honeydo/chores/{id}/send-to-planner", async (string id, HoneyDoService hd, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var ingest = await hd.BuildPlannerIngestItemAsync(id, ct);
    if (ingest is null)
    {
        return Results.NotFound();
    }

    var created = await dispatcher.SendIngestAsync("planner", ingest, ct);
    return created is null
        ? Results.Problem("Planner module is not reachable via discovery.", statusCode: StatusCodes.Status503ServiceUnavailable)
        : Results.Ok(created);
});

app.MapPost("/api/honeydo/sync-planner", async (HoneyDoService hd, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var events = await hd.BuildPlannerSyncEventsAsync(ct);
    await dispatcher.PublishEventsAsync(events, ct);
    return Results.Ok(new { syncedChores = events.Count });
});

app.Run();

/// <summary>Entry point marker for integration testing.</summary>
public partial class Program;

/// <summary>Request payload for creating or updating a honey-do chore.</summary>
public sealed record SaveChoreRequest(
    string Title,
    string? RequestedBy = null,
    string? Area = null,
    TaskPriority Priority = TaskPriority.Normal,
    bool IsLowImpact = true,
    int? RecurrenceDays = null,
    DateTimeOffset? DueUtc = null,
    string? SkillName = null,
    IReadOnlyList<string>? Tags = null);
