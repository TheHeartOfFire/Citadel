using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();
const string ModuleId = "biometrics";

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Citadel Biometrics",
    Version: "0.1.0",
    Description: "Sleep, HRV, recovery, and personal health telemetry.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Metrics, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/metrics", () => Results.Ok(new[]
{
    new MetricCardDto("bio-hrv", ModuleId, "HRV", "--", "ms", Category: MetricCategory.Biometrics)
}));
app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) => Results.Accepted(value: new { received = envelope.EventId }));

app.MapGet("/citadel/sidebar/ui", () => Results.Ok(new SidebarPanelDto(
    ModuleId,
    "Citadel Biometrics",
    [
        new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Telemetry"),
        new SidebarWidgetDto("m1", SidebarWidgetKind.Metric, "HRV", "-- ms")
    ])));

app.MapGet("/", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:24px;'><h1>Citadel Biometrics (Scaffold)</h1></body></html>", "text/html"));
app.MapGet("/citadel/sidebar", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:16px;'><h3>Citadel Biometrics</h3><p>Skeleton Ready</p></body></html>", "text/html"));

app.Run();
