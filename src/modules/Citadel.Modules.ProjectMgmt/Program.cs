using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();
const string ModuleId = "project-mgmt";

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Citadel Projects",
    Version: "0.1.0",
    Description: "Long-horizon project phases, milestones, and dependency pipelines.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/tasks", () => Results.Ok(Array.Empty<CompiledTaskDto>()));
app.MapPost("/citadel/tasks/{id}/toggle", (string id) => Results.NotFound());
app.MapGet("/citadel/metrics", () => Results.Ok(new[]
{
    new MetricCardDto("pm-active", ModuleId, "Active Projects", "0", Category: MetricCategory.Productivity)
}));
app.MapPost("/citadel/ingest", (IngestItemDto item) => Results.Created("/citadel/tasks", new { accepted = item.RawText }));
app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) => Results.Accepted(value: new { received = envelope.EventId }));

app.MapGet("/citadel/sidebar/ui", () => Results.Ok(new SidebarPanelDto(
    ModuleId,
    "Citadel Projects",
    [
        new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Project Pipelines"),
        new SidebarWidgetDto("m1", SidebarWidgetKind.Metric, "Active Projects", "0")
    ])));

app.MapGet("/", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:24px;'><h1>Citadel Projects (Scaffold)</h1></body></html>", "text/html"));
app.MapGet("/citadel/sidebar", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:16px;'><h3>Citadel Projects</h3><p>Skeleton Ready</p></body></html>", "text/html"));

app.Run();
