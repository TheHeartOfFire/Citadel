using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.ProjectMgmt.Data;
using Citadel.Modules.ProjectMgmt.Domain;
using Citadel.Modules.ProjectMgmt.Services;
using Citadel.Modules.Sdk;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel");
var dbPath = Path.Combine(appDataDir, "project-mgmt.db");

builder.Services.AddCitadelModuleDefaults();
builder.Services.AddDbContext<ProjectMgmtDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<ProjectMgmtService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProjectMgmtDbContext>();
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
    Id: ProjectMgmtService.ModuleId,
    Name: "Citadel Projects",
    Version: "0.1.0",
    Description: "Project phases, milestone roadmaps, and sequential/async task pipelines.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/tasks", async (ProjectMgmtService pm, CancellationToken ct) =>
    Results.Ok(await pm.GetUnblockedCitadelTasksAsync(ct)));

app.MapPost("/citadel/tasks/{id}/toggle", async (
    string id,
    ProjectMgmtService pm,
    ISpokeDispatcher dispatcher,
    HttpContext ctx,
    CancellationToken ct) =>
{
    var cid = ctx.Request.Headers[CitadelHeaders.CorrelationId].FirstOrDefault();
    var outcome = await pm.ToggleTaskAsync(id, cid, ct);
    if (outcome is null)
    {
        return Results.NotFound();
    }

    await dispatcher.PublishEventsAsync(outcome.EmittedEvents, ct);
    var t = outcome.Task;
    return Results.Ok(new CompiledTaskDto(t.Id, ProjectMgmtService.ModuleId, t.Title, t.IsCompleted, t.Priority, IntentionScope.Weekly, Tags: t.Tags));
});

app.MapGet("/citadel/metrics", async (ProjectMgmtService pm, CancellationToken ct) =>
    Results.Ok(await pm.GetMetricCardsAsync(ct)));

app.MapPost("/citadel/ingest", async (IngestItemDto item, ProjectMgmtService pm, CancellationToken ct) =>
{
    var created = await pm.IngestAsync(item, ct);
    var dto = new CompiledTaskDto(created.Id, ProjectMgmtService.ModuleId, created.Title, created.IsCompleted, created.Priority, IntentionScope.Weekly, Tags: created.Tags);
    return Results.Created($"/citadel/tasks/{created.Id}", dto);
});

app.MapPost("/citadel/events", async (CitadelEventEnvelope envelope, ProjectMgmtService pm, CancellationToken ct) =>
{
    var applied = await pm.HandleExternalEventAsync(envelope, ct);
    return Results.Accepted(value: new { received = envelope.EventId, envelope.EventType, applied });
});

app.MapGet("/citadel/sidebar/ui", async (ProjectMgmtService pm, CancellationToken ct) =>
{
    var metrics = await pm.GetMetricCardsAsync(ct);
    var unblocked = await pm.GetUnblockedCitadelTasksAsync(ct);

    var widgets = new List<SidebarWidgetDto>();
    foreach (var m in metrics)
    {
        widgets.Add(new SidebarWidgetDto(m.Id, SidebarWidgetKind.Metric, m.Label, m.Value));
    }

    if (unblocked.Count > 0)
    {
        widgets.Add(new SidebarWidgetDto("h-next", SidebarWidgetKind.Heading, $"Next Unblocked ({unblocked.Count})"));
        foreach (var t in unblocked.Take(6))
        {
            widgets.Add(new SidebarWidgetDto(
                $"pm-{t.Id}",
                SidebarWidgetKind.ToggleItem,
                t.Title,
                ActionMethod: "POST",
                ActionPath: $"/citadel/tasks/{t.Id}/toggle",
                IsChecked: t.IsCompleted));
        }
    }

    return Results.Ok(new SidebarPanelDto(ProjectMgmtService.ModuleId, "Citadel Projects", widgets));
});

app.MapGet("/citadel/sidebar", async (ProjectMgmtService pm, CancellationToken ct) =>
{
    var unblocked = await pm.GetUnblockedCitadelTasksAsync(ct);
    var items = string.Join("", unblocked.Select(t => $"<li>{System.Net.WebUtility.HtmlEncode(t.Title)}</li>"));
    return Results.Content(
        $"<html><body style='background:#050510;color:#E6F1FF;font-family:Inter,sans-serif;padding:16px;'><h3 style='color:#5865F2;'>Citadel Projects</h3><ul>{items}</ul></body></html>",
        "text/html");
});

app.MapGet("/api/pm/dashboard", async (ProjectMgmtService pm, CancellationToken ct) =>
{
    var (projects, phases, tasks) = await pm.GetSnapshotAsync(ct);
    var metrics = await pm.GetMetricCardsAsync(ct);
    return Results.Ok(new { Projects = projects, Phases = phases, Tasks = tasks, Metrics = metrics });
});

app.MapPost("/api/pm/projects", async (CreatePmProjectRequest req, ProjectMgmtService pm, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var created = await pm.CreateProjectAsync(req.Name, req.Description, ct);
    await dispatcher.PublishEventsAsync([ProjectMgmtService.BuildProjectEvent("ProjectCreated", created.Id, created.Name, created.IsCompleted)], ct);
    return Results.Created("/api/pm/projects", created);
});

app.MapPut("/api/pm/projects/{id}", async (string id, CreatePmProjectRequest req, ProjectMgmtService pm, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var updated = await pm.UpdateProjectAsync(id, req.Name, req.Description, ct);
    if (updated is null)
    {
        return Results.NotFound();
    }

    await dispatcher.PublishEventsAsync([ProjectMgmtService.BuildProjectEvent("ProjectUpdated", updated.Id, updated.Name, updated.IsCompleted)], ct);
    return Results.Ok(updated);
});

app.MapDelete("/api/pm/projects/{id}", async (string id, ProjectMgmtService pm, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    if (!await pm.DeleteProjectAsync(id, ct))
    {
        return Results.NotFound();
    }

    await dispatcher.PublishEventsAsync([ProjectMgmtService.BuildProjectEvent("ProjectDeleted", id, string.Empty)], ct);
    return Results.NoContent();
});

app.MapPost("/api/pm/sync-planner", async (ProjectMgmtService pm, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var (projects, _, _) = await pm.GetSnapshotAsync(ct);
    var projectEvents = projects
        .Select(p => ProjectMgmtService.BuildProjectEvent("ProjectUpdated", p.Id, p.Name, p.IsCompleted))
        .ToArray();
    var taskEvents = await pm.BuildUnblockedTaskSyncEventsAsync(ct);

    await dispatcher.PublishEventsAsync([.. projectEvents, .. taskEvents], ct);
    return Results.Ok(new { syncedProjects = projectEvents.Length, syncedTasks = taskEvents.Count });
});

app.MapPost("/api/pm/tasks/{id}/send-to-planner", async (string id, ProjectMgmtService pm, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var ingest = await pm.BuildPlannerIngestItemAsync(id, ct);
    if (ingest is null)
    {
        return Results.NotFound();
    }

    var created = await dispatcher.SendIngestAsync("planner", ingest, ct);
    return created is null
        ? Results.Problem("Planner module is not reachable via discovery.", statusCode: StatusCodes.Status503ServiceUnavailable)
        : Results.Ok(created);
});

app.MapPost("/api/pm/phases", async (CreatePmPhaseRequest req, ProjectMgmtService pm, CancellationToken ct) =>
    Results.Created("/api/pm/phases", await pm.AddPhaseAsync(req.ProjectId, req.Name, req.TargetDateUtc, ct)));

app.MapPost("/api/pm/tasks", async (CreatePmTaskRequest req, ProjectMgmtService pm, CancellationToken ct) =>
    Results.Created("/api/pm/tasks", await pm.AddTaskAsync(req.PhaseId, req.Title, req.ExecutionMode, req.Priority, req.SkillName, ct: ct)));

app.Run();

/// <summary>Entry point marker for integration testing.</summary>
public partial class Program;

/// <summary>Request payload for creating a project.</summary>
public sealed record CreatePmProjectRequest(string Name, string? Description = null);

/// <summary>Request payload for adding a phase to a project.</summary>
public sealed record CreatePmPhaseRequest(string ProjectId, string Name, DateTimeOffset? TargetDateUtc = null);

/// <summary>Request payload for adding a task to a phase.</summary>
public sealed record CreatePmTaskRequest(
    string PhaseId,
    string Title,
    ProjectExecutionMode ExecutionMode = ProjectExecutionMode.Sequential,
    TaskPriority Priority = TaskPriority.Normal,
    string? SkillName = null);
