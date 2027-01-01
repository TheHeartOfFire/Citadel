using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();
const string ModuleId = "budget";

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Citadel Budget",
    Version: "0.1.0",
    Description: "Zero-based budgeting, bill radar, and household net worth tracking.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Metrics, ModuleCapability.Calendar, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/metrics", () => Results.Ok(new[]
{
    new MetricCardDto("budget-status", ModuleId, "Budget Status", "Skeleton", Category: MetricCategory.Finance)
}));

app.MapGet("/citadel/calendar", () => Results.Ok(Array.Empty<CalendarEventDto>()));

app.MapPost("/citadel/ingest", (IngestItemDto item) =>
    Results.Created("/citadel/metrics", new { accepted = item.RawText }));

app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) =>
    Results.Accepted(value: new { received = envelope.EventId }));

app.MapGet("/citadel/sidebar/ui", () => Results.Ok(new SidebarPanelDto(
    ModuleId,
    "Citadel Budget",
    [
        new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Personal Budget"),
        new SidebarWidgetDto("m1", SidebarWidgetKind.Metric, "Status", "Skeleton Ready")
    ])));

app.MapGet("/", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:24px;'><h1>Citadel Budget (Scaffold)</h1></body></html>", "text/html"));
app.MapGet("/citadel/sidebar", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:16px;'><h3>Citadel Budget</h3><p>Skeleton Ready</p></body></html>", "text/html"));

app.Run();
