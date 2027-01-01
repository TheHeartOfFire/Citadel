using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Planner.Data;
using Citadel.Modules.Planner.Domain;
using Citadel.Modules.Planner.Services;
using Citadel.Modules.Sdk;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel");
var dbPath = Path.Combine(appDataDir, "planner.db");

builder.Services.AddCitadelModuleDefaults();
builder.Services.AddDbContext<PlannerDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<PlannerService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PlannerDbContext>();
    var dir = Path.GetDirectoryName(db.Database.GetDbConnection().DataSource);
    if (!string.IsNullOrWhiteSpace(dir))
    {
        Directory.CreateDirectory(dir);
    }

    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "Projects" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_Projects" PRIMARY KEY,
            "Name" TEXT NOT NULL,
            "RotationOrder" INTEGER NOT NULL,
            "LastFocusedUtc" TEXT NULL,
            "HardDeadlineUtc" TEXT NULL,
            "DeadlineLeadDays" INTEGER NOT NULL,
            "IsCompleted" INTEGER NOT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "ProcessedEvents" (
            "EventId" TEXT NOT NULL CONSTRAINT "PK_ProcessedEvents" PRIMARY KEY,
            "EventType" TEXT NOT NULL,
            "ProcessedUtc" TEXT NOT NULL
        );
        """);

    var conn = db.Database.GetDbConnection();
    await conn.OpenAsync();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('TimeBlocks') WHERE name = 'Recurrence';";
    var hasRecurrence = Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
    if (!hasRecurrence)
    {
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "TimeBlocks" ADD COLUMN "Recurrence" TEXT NOT NULL DEFAULT 'None';
            """);
    }
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCitadelSpoke(new ModuleManifest(
    Id: PlannerService.ModuleId,
    Name: "Citadel Planner",
    Version: "0.1.0",
    Description: "Bandwidth-aware schedule, radar tasks, habit streaks, and RPG skill progression.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Calendar, ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/tasks", async (PlannerService planner, CancellationToken ct) =>
{
    var radar = await planner.GetHubProjectedTasksAsync(ct: ct);
    var projected = radar.Select(t =>
        new CompiledTaskDto(t.Id, PlannerService.ModuleId, t.Title, t.IsCompleted, t.Priority, t.Scope, t.DueUtc, t.Tags)).ToArray();
    return Results.Ok(projected);
});

app.MapPost("/citadel/tasks/{id}/toggle", async (
    string id,
    DateTimeOffset? completedAtUtc,
    PlannerService planner,
    ISpokeDispatcher dispatcher,
    HttpContext ctx,
    CancellationToken ct) =>
{
    var cid = ctx.Request.Headers[CitadelHeaders.CorrelationId].FirstOrDefault();
    var outcome = await planner.ToggleTaskAsync(id, cid, completedAtUtc, ct);
    if (outcome is null)
    {
        return Results.NotFound();
    }

    await dispatcher.PublishEventsAsync(outcome.EmittedEvents, ct);
    var t = outcome.Task;
    return Results.Ok(new CompiledTaskDto(t.Id, PlannerService.ModuleId, t.Title, t.IsCompleted, t.Priority, t.Scope, t.DueUtc, t.Tags));
});

app.MapGet("/citadel/calendar", async (DateTimeOffset? from, DateTimeOffset? to, PlannerService planner, CancellationToken ct) =>
{
    var start = from ?? DateTimeOffset.UtcNow.Date;
    var end = to ?? start.AddDays(7);
    var blocks = await planner.GetTimeBlocksAsync(start, end, ct);
    var events = blocks.Select(b =>
        new CalendarEventDto(
            b.Id,
            PlannerService.ModuleId,
            b.Title,
            b.StartUtc,
            b.EndUtc,
            b.Bandwidth.ToString(),
            b.Bandwidth == BandwidthMode.Leisure ? "AccentGlow" : "AccentPrimary",
            $"/")).ToArray();
    return Results.Ok(events);
});

app.MapGet("/citadel/metrics", async (PlannerService planner, CancellationToken ct) =>
    Results.Ok(await planner.GetMetricCardsAsync(ct)));

app.MapPost("/citadel/ingest", async (IngestItemDto item, PlannerService planner, CancellationToken ct) =>
{
    var parsed = QuickCaptureParser.Parse(item);
    var created = await planner.CreateTaskAsync(
        parsed.Title,
        parsed.Priority,
        parsed.Scope,
        TaskImpact.LowImpact,
        parsed.SkillName,
        tags: parsed.Tags,
        ct: ct);

    var dto = new CompiledTaskDto(created.Id, PlannerService.ModuleId, created.Title, created.IsCompleted, created.Priority, created.Scope, created.DueUtc, created.Tags);
    return Results.Created($"/citadel/tasks/{created.Id}", dto);
});

app.MapPost("/citadel/events", async (CitadelEventEnvelope envelope, PlannerService planner, CancellationToken ct) =>
{
    var applied = await planner.HandleExternalEventAsync(envelope, ct);
    return Results.Accepted(value: new { received = envelope.EventId, envelope.EventType, applied });
});

app.MapGet("/citadel/history", async (DateTimeOffset? from, DateTimeOffset? to, PlannerService planner, CancellationToken ct) =>
{
    var end = to ?? DateTimeOffset.UtcNow;
    var start = from ?? DateTimeOffset.MinValue;
    return Results.Ok(await planner.GetHistorySummaryAsync(start, end, ct));
});

app.MapGet("/citadel/projects/focus", async (PlannerService planner, CancellationToken ct) =>
    Results.Ok(await planner.GetProjectFocusAsync(ct: ct)));

app.MapPost("/citadel/projects/{id}/focus", async (string id, PlannerService planner, CancellationToken ct) =>
    await planner.MarkProjectFocusedAsync(id, ct: ct) ? Results.Ok() : Results.NotFound());

app.MapGet("/citadel/habits", async (PlannerService planner, CancellationToken ct) =>
    Results.Ok(await planner.GetHabitsAsync(ct)));

app.MapPost("/citadel/habits/{id}/checkin", async (string id, PlannerService planner, CancellationToken ct) =>
{
    var updated = await planner.CheckInHabitAsync(id, ct: ct);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapGet("/api/planner/dashboard", async (DateOnly? date, PlannerService planner, CancellationToken ct) =>
{
    var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
    var dayStart = new DateTimeOffset(targetDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
    var dayEnd = dayStart.AddDays(1);
    var now = DateTimeOffset.UtcNow;

    var allTasks = await planner.GetAllTasksAsync(ct);
    var radar = RadarFilter.GetActiveRadar(allTasks, now);
    var lowHangingFruit = RadarFilter.GetLowHangingFruit(allTasks, now);
    var blocks = await planner.GetTimeBlocksAsync(dayStart, dayEnd, ct);
    var metrics = await planner.GetMetricCardsAsync(ct);
    var focus = await planner.GetProjectFocusAsync(now, ct);
    var habits = await planner.GetHabitsAsync(ct);
    var skills = await planner.GetSkillsAsync(ct);
    var rpg = await planner.GetRpgProfileAsync(ct);

    return Results.Ok(new
    {
        Date = targetDate,
        Metrics = metrics,
        ProjectFocus = focus,
        RadarTasks = radar,
        LowHangingFruit = lowHangingFruit,
        Blocks = blocks,
        Habits = habits,
        Skills = skills,
        Rpg = rpg
    });
});

app.MapPost("/api/planner/blocks", async (CreateTimeBlockRequest req, PlannerService planner, CancellationToken ct) =>
{
    var created = await planner.CreateTimeBlockAsync(req.Title, req.StartUtc, req.EndUtc, req.Bandwidth, req.LinkedTaskId, req.Recurrence, ct);
    return Results.Created($"/api/planner/blocks/{created.Id}", created);
});

app.MapPut("/api/planner/blocks/{id}", async (string id, CreateTimeBlockRequest req, PlannerService planner, CancellationToken ct) =>
{
    var updated = await planner.UpdateTimeBlockAsync(id, req.Title, req.StartUtc, req.EndUtc, req.Bandwidth, req.Recurrence, ct);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapDelete("/api/planner/blocks/{id}", async (string id, PlannerService planner, CancellationToken ct) =>
    await planner.DeleteTimeBlockAsync(id, ct) ? Results.NoContent() : Results.NotFound());

app.MapPost("/api/planner/projects", async (CreateProjectRequest req, PlannerService planner, CancellationToken ct) =>
    Results.Created("/api/planner/projects", await planner.AddProjectAsync(req.Name, req.RotationOrder, req.HardDeadlineUtc, req.DeadlineLeadDays, ct)));

app.MapPost("/api/planner/habits", async (CreateHabitRequest req, PlannerService planner, CancellationToken ct) =>
    Results.Created("/api/planner/habits", await planner.CreateHabitAsync(req.Title, req.SkillName, ct)));

app.MapGet("/citadel/sidebar", async (PlannerService planner, CancellationToken ct) =>
    Results.Content(await RenderPlannerHtmlAsync(planner, compact: true, ct), "text/html"));

app.MapGet("/citadel/sidebar/ui", async (PlannerService planner, CancellationToken ct) =>
{
    var now = DateTimeOffset.UtcNow;
    var metrics = await planner.GetMetricCardsAsync(ct);
    var focus = await planner.GetProjectFocusAsync(now, ct);
    var radar = RadarFilter.GetActiveRadar(await planner.GetAllTasksAsync(ct), now);
    var habits = await planner.GetHabitsAsync(ct);

    var widgets = new List<SidebarWidgetDto>();

    foreach (var m in metrics)
    {
        widgets.Add(new SidebarWidgetDto(m.Id, SidebarWidgetKind.Metric, m.Label, m.Value));
    }

    if (focus.ActiveProject is not null)
    {
        widgets.Add(new SidebarWidgetDto("h-focus", SidebarWidgetKind.Heading, "Project Focus"));
        widgets.Add(new SidebarWidgetDto(
            $"focus-{focus.ActiveProject.Id}",
            SidebarWidgetKind.ActionButton,
            $"Rotate: {focus.ActiveProject.Name}",
            ActionMethod: "POST",
            ActionPath: $"/citadel/projects/{focus.ActiveProject.Id}/focus"));
    }

    if (radar.Count > 0)
    {
        widgets.Add(new SidebarWidgetDto("h-radar", SidebarWidgetKind.Heading, $"On Radar ({radar.Count})"));
        foreach (var t in radar.Take(6))
        {
            widgets.Add(new SidebarWidgetDto(
                $"task-{t.Id}",
                SidebarWidgetKind.ToggleItem,
                t.Title,
                Value: t.SkillName is not null ? $"+{t.SkillName}" : t.Priority.ToString(),
                ActionMethod: "POST",
                ActionPath: $"/citadel/tasks/{t.Id}/toggle",
                IsChecked: t.IsCompleted));
        }
    }

    if (habits.Count > 0)
    {
        widgets.Add(new SidebarWidgetDto("h-habits", SidebarWidgetKind.Heading, "Daily Habits"));
        foreach (var h in habits.Take(4))
        {
            widgets.Add(new SidebarWidgetDto(
                $"hab-{h.Id}",
                SidebarWidgetKind.ActionButton,
                $"Check In: {h.Title} ({h.CurrentStreak}d)",
                ActionMethod: "POST",
                ActionPath: $"/citadel/habits/{h.Id}/checkin"));
        }
    }

    return Results.Ok(new SidebarPanelDto(PlannerService.ModuleId, "Citadel Planner", widgets));
});

app.MapPost("/ui/add", async (HttpRequest req, PlannerService planner, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var raw = form["rawText"].ToString();
    var returnTo = form["returnTo"].ToString();
    if (!string.IsNullOrWhiteSpace(raw))
    {
        var parsed = QuickCaptureParser.Parse(new IngestItemDto(raw, PlannerService.ModuleId));
        await planner.CreateTaskAsync(parsed.Title, parsed.Priority, parsed.Scope, TaskImpact.LowImpact, parsed.SkillName, tags: parsed.Tags, ct: ct);
    }

    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.MapPost("/ui/toggle/{id}", async (string id, HttpRequest req, PlannerService planner, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var returnTo = form["returnTo"].ToString();
    var outcome = await planner.ToggleTaskAsync(id, ct: ct);
    if (outcome is not null)
    {
        await dispatcher.PublishEventsAsync(outcome.EmittedEvents, ct);
    }

    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.MapPost("/ui/projects/add", async (HttpRequest req, PlannerService planner, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var name = form["name"].ToString();
    var returnTo = form["returnTo"].ToString();
    if (!string.IsNullOrWhiteSpace(name))
    {
        await planner.AddProjectAsync(name, ct: ct);
    }

    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.MapPost("/ui/projects/{id}/rotate", async (string id, HttpRequest req, PlannerService planner, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var returnTo = form["returnTo"].ToString();
    await planner.MarkProjectFocusedAsync(id, ct: ct);
    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.MapPost("/ui/habits/add", async (HttpRequest req, PlannerService planner, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var title = form["title"].ToString();
    var returnTo = form["returnTo"].ToString();
    if (!string.IsNullOrWhiteSpace(title))
    {
        await planner.CreateHabitAsync(title, ct: ct);
    }

    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.MapPost("/ui/habits/{id}/checkin", async (string id, HttpRequest req, PlannerService planner, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var returnTo = form["returnTo"].ToString();
    await planner.CheckInHabitAsync(id, ct: ct);
    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.MapPost("/ui/blocks/add", async (HttpRequest req, PlannerService planner, CancellationToken ct) =>
{
    var form = await req.ReadFormAsync(ct);
    var title = form["title"].ToString();
    var startTimeText = form["startTime"].ToString();
    var durationText = form["durationMinutes"].ToString();
    var bandwidthText = form["bandwidth"].ToString();
    var returnTo = form["returnTo"].ToString();

    if (!string.IsNullOrWhiteSpace(title))
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startTime = TimeOnly.TryParse(startTimeText, out var parsedTime) ? parsedTime : new TimeOnly(9, 0);
        var duration = int.TryParse(durationText, out var mins) && mins > 0 ? mins : 60;
        var bandwidth = Enum.TryParse<BandwidthMode>(bandwidthText, ignoreCase: true, out var mode) ? mode : BandwidthMode.Focused;

        var startUtc = new DateTimeOffset(today.ToDateTime(startTime), TimeSpan.Zero);
        await planner.CreateTimeBlockAsync(title, startUtc, startUtc.AddMinutes(duration), bandwidth, ct: ct);
    }

    return Results.Redirect(returnTo == "/citadel/sidebar" ? "/citadel/sidebar" : "/");
});

app.Run();

static async Task<string> RenderPlannerHtmlAsync(PlannerService planner, bool compact, CancellationToken ct)
{
    var all = await planner.GetAllTasksAsync(ct);
    var now = DateTimeOffset.UtcNow;
    var radar = RadarFilter.GetActiveRadar(all, now);
    var fruit = RadarFilter.GetLowHangingFruit(all, now);
    var metrics = await planner.GetMetricCardsAsync(ct);
    var focus = await planner.GetProjectFocusAsync(now, ct);
    var habits = await planner.GetHabitsAsync(ct);
    var blocks = await planner.GetTimeBlocksAsync(now.Date, now.Date.AddDays(1), ct);
    var returnPath = compact ? "/citadel/sidebar" : "/";

    var focusHtml = focus.ActiveProject is null
        ? "<div class='card'><div class='label'>Project Focus</div><div class='val'>No active projects</div></div>"
        : $"<div class='card'><div class='row'><div><div class='label'>Current Project Focus {(focus.IsDeadlineOverride ? "<span class='tag'>DEADLINE OVERRIDE</span>" : "")}</div><div class='val'>{System.Net.WebUtility.HtmlEncode(focus.ActiveProject.Name)}</div></div><form method='post' action='/ui/projects/{focus.ActiveProject.Id}/rotate'><input type='hidden' name='returnTo' value='{returnPath}' /><button type='submit' class='btn-sm'>Rotate Focus</button></form></div></div>";

    var blocksHtml = string.Join("", blocks.Select(b =>
        $"<li><div class='row'><div><strong>{System.Net.WebUtility.HtmlEncode(b.Title)}</strong> <span class='tag'>{b.Bandwidth}</span></div><span class='skill'>{b.StartUtc:HH:mm}–{b.EndUtc:HH:mm}</span></div></li>"));

    var habitsHtml = string.Join("", habits.Select(h =>
        $"<li><div class='row'><div><strong>{System.Net.WebUtility.HtmlEncode(h.Title)}</strong> <span class='skill'>{h.CurrentStreak}d streak</span></div><form method='post' action='/ui/habits/{h.Id}/checkin'><input type='hidden' name='returnTo' value='{returnPath}' /><button type='submit' class='btn-sm'>Check In</button></form></div></li>"));

    var itemsHtml = string.Join("", radar.Select(t =>
        $"<li><div class='row'><div><strong>{System.Net.WebUtility.HtmlEncode(t.Title)}</strong> <span class='tag'>{t.Priority}</span> {(t.SkillName is not null ? $"<span class='skill'>+{System.Net.WebUtility.HtmlEncode(t.SkillName)}</span>" : "")}</div><form method='post' action='/ui/toggle/{t.Id}'><input type='hidden' name='returnTo' value='{returnPath}' /><button type='submit' class='btn-sm'>Done</button></form></div></li>"));

    var metricsHtml = string.Join("", metrics.Select(m =>
        $"<div class='card'><div class='label'>{System.Net.WebUtility.HtmlEncode(m.Label)}</div><div class='val'>{System.Net.WebUtility.HtmlEncode(m.Value)}</div></div>"));

    var widthStyle = compact ? "max-width:360px;" : "max-width:900px;";
    return $$"""
        <!DOCTYPE html>
        <html>
        <head>
          <meta charset="utf-8" />
          <title>Citadel Planner</title>
          <style>
            body { background:#050510; color:#E6F1FF; font-family:Inter,Segoe UI,sans-serif; margin:0; padding:20px; }
            .wrap { {{widthStyle}} margin:0 auto; }
            h1 { color:#5865F2; margin-top:0; }
            .grid { display:flex; gap:12px; flex-wrap:wrap; margin-bottom:16px; }
            .card { background:#11051F; border:1px solid #2C2540; border-radius:10px; padding:12px 16px; min-width:130px; flex:1; }
            .label { color:#AEB9CC; font-size:12px; }
            .val { font-size:20px; font-weight:700; color:#E6F1FF; }
            .add { display:flex; gap:8px; margin-bottom:12px; flex-wrap:wrap; }
            input, select { background:#11051F; color:#E6F1FF; border:1px solid #2C2540; border-radius:8px; padding:10px 12px; }
            input[type=text] { flex:1; min-width:160px; }
            button { background:#5865F2; color:#E6F1FF; border:none; border-radius:8px; padding:10px 14px; cursor:pointer; font-weight:600; }
            .btn-sm { background:#1A1429; border:1px solid #5865F2; padding:5px 10px; font-size:12px; }
            .row { display:flex; justify-content:space-between; align-items:center; gap:8px; }
            .tag { color:#9B5CDB; font-size:12px; margin-left:6px; }
            .skill { color:#5865F2; font-size:12px; margin-left:6px; }
            ul { list-style:none; padding:0; }
            li { background:#1A1429; border:1px solid #2C2540; border-radius:8px; padding:10px 12px; margin-bottom:8px; }
          </style>
        </head>
        <body>
          <div class="wrap">
            <h1>Citadel Planner</h1>
            <div class="grid">{{metricsHtml}}</div>
            <div style="margin-bottom:16px;">{{focusHtml}}</div>
            <form class="add" method="post" action="/ui/add">
              <input type="hidden" name="returnTo" value="{{returnPath}}" />
              <input type="text" name="rawText" placeholder="Add task (!high @today +Skill #tag)..." required />
              <button type="submit">Add Task</button>
            </form>
            <h3>On Radar ({{radar.Count}}) · Low-Hanging Fruit ({{fruit.Count}})</h3>
            <ul>{{itemsHtml}}</ul>
            <h3>Today's Schedule ({{blocks.Count}})</h3>
            <form class="add" method="post" action="/ui/blocks/add">
              <input type="hidden" name="returnTo" value="{{returnPath}}" />
              <input type="text" name="title" placeholder="Block title (e.g. Work, Dishes, Leisure)..." required />
              <input type="time" name="startTime" value="09:00" />
              <input type="number" name="durationMinutes" value="60" min="5" max="720" style="width:80px;" />
              <select name="bandwidth">
                <option value="Elastic">Elastic</option>
                <option value="Focused" selected>Focused</option>
                <option value="Leisure">Leisure</option>
              </select>
              <button type="submit">Schedule</button>
            </form>
            <ul>{{blocksHtml}}</ul>
            <h3>Daily Habits ({{habits.Count}})</h3>
            <form class="add" method="post" action="/ui/habits/add">
              <input type="hidden" name="returnTo" value="{{returnPath}}" />
              <input type="text" name="title" placeholder="New daily habit..." required />
              <button type="submit">Add Habit</button>
            </form>
            <ul>{{habitsHtml}}</ul>
            <form class="add" method="post" action="/ui/projects/add">
              <input type="hidden" name="returnTo" value="{{returnPath}}" />
              <input type="text" name="name" placeholder="Add project to rotation..." required />
              <button type="submit">Add Project</button>
            </form>
          </div>
        </body>
        </html>
        """;
}

/// <summary>Entry point marker for integration testing.</summary>
public partial class Program;

/// <summary>Request payload for creating a scheduled time block.</summary>
public sealed record CreateTimeBlockRequest(
    string Title,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    BandwidthMode Bandwidth = BandwidthMode.Focused,
    string? LinkedTaskId = null,
    RecurrencePattern Recurrence = RecurrencePattern.None);

/// <summary>Request payload for adding a project to the focus rotation.</summary>
public sealed record CreateProjectRequest(
    string Name,
    int RotationOrder = 1,
    DateTimeOffset? HardDeadlineUtc = null,
    int DeadlineLeadDays = 14);

/// <summary>Request payload for creating a daily habit.</summary>
public sealed record CreateHabitRequest(string Title, string? SkillName = null);
