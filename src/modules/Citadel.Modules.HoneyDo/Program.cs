using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();
const string ModuleId = "honey-do";

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Citadel Honey-Do",
    Version: "0.1.0",
    Description: "Shared household chores syncing with Planner and RPG skill XP.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Tasks, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/tasks", () => Results.Ok(Array.Empty<CompiledTaskDto>()));
app.MapPost("/citadel/tasks/{id}/toggle", (string id) => Results.NotFound());
app.MapPost("/citadel/ingest", (IngestItemDto item) => Results.Created("/citadel/tasks", new { accepted = item.RawText }));
app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) => Results.Accepted(value: new { received = envelope.EventId }));

app.MapGet("/citadel/sidebar/ui", () => Results.Ok(new SidebarPanelDto(
    ModuleId,
    "Citadel Honey-Do",
    [
        new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Household Chores"),
        new SidebarWidgetDto("t1", SidebarWidgetKind.Text, "No chores queued yet.")
    ])));

app.MapGet("/", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:24px;'><h1>Citadel Honey-Do (Scaffold)</h1></body></html>", "text/html"));
app.MapGet("/citadel/sidebar", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:16px;'><h3>Citadel Honey-Do</h3><p>Skeleton Ready</p></body></html>", "text/html"));

app.Run();
