using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();
const string ModuleId = "citadel-ai";

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Citadel AI Advisor",
    Version: "0.1.0",
    Description: "Optional, zero-trust-by-default LifeOS advisor with local LLM & audit log support.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Metrics, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/metrics", () => Results.Ok(new[]
{
    new MetricCardDto("ai-mode", ModuleId, "AI Trust Mode", "Zero-Trust (Off)", Category: MetricCategory.Custom)
}));
app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) => Results.Accepted(value: new { received = envelope.EventId }));

app.MapGet("/citadel/sidebar/ui", () => Results.Ok(new SidebarPanelDto(
    ModuleId,
    "Citadel AI Advisor",
    [
        new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Advisor Status"),
        new SidebarWidgetDto("m1", SidebarWidgetKind.Metric, "Default Policy", "Off (Zero-Trust)")
    ])));

app.MapGet("/", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:24px;'><h1>Citadel AI Advisor (Scaffold)</h1></body></html>", "text/html"));
app.MapGet("/citadel/sidebar", () => Results.Content("<html><body style='background:#050510;color:#E6F1FF;font-family:sans-serif;padding:16px;'><h3>Citadel AI Advisor</h3><p>Zero-Trust Ready</p></body></html>", "text/html"));

app.Run();
