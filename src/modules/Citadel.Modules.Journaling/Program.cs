using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();
const string ModuleId = "journaling";

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Citadel Journal",
    Version: "0.1.0",
    Description: "Private local-first daily journaling, reflection prompts, and mood trends.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/metrics", () => Results.Ok(new[]
{
    new MetricCardDto("jrn-entries", ModuleId, "Journal Entries", "0", Category: MetricCategory.Custom)
}));
app.MapPost("/citadel/ingest", (IngestItemDto item) => Results.Created("/citadel/metrics", new { accepted = "[REDACTED]" }));
app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) => Results.Accepted(value: new { received = envelope.EventId }));

app.MapGet("/citadel/sidebar/ui", () => Results.Ok(new SidebarPanelDto(
    ModuleId,
    "Citadel Journal",
    [
        new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Daily Reflection"),
        new SidebarWidgetDto("m1", SidebarWidgetKind.Metric, "Entries", "0")
    ])));

app.MapGet("/", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:24px;'><h1>Citadel Journal (Scaffold)</h1></body></html>", "text/html"));
app.MapGet("/citadel/sidebar", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:16px;'><h3>Citadel Journal</h3><p>Skeleton Ready</p></body></html>", "text/html"));

app.Run();
