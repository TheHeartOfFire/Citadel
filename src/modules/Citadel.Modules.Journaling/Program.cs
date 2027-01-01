using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Journaling.Data;
using Citadel.Modules.Journaling.Domain;
using Citadel.Modules.Journaling.Services;
using Citadel.Modules.Sdk;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel");
var dbPath = Path.Combine(appDataDir, "journaling.db");

builder.Services.AddCitadelModuleDefaults();
builder.Services.AddDbContext<JournalingDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<JournalingService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<JournalingDbContext>();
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
    Id: JournalingService.ModuleId,
    Name: "Citadel Journal",
    Version: "0.1.0",
    Description: "Private local-first daily journaling, reflection prompts, and mood trends.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/metrics", async (JournalingService journal, CancellationToken ct) =>
    Results.Ok(await journal.GetMetricCardsAsync(ct: ct)));

app.MapPost("/citadel/ingest", async (IngestItemDto item, JournalingService journal, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var created = await journal.IngestAsync(item, ct);
    await dispatcher.PublishEventsAsync([JournalingService.BuildEntryCreatedEvent(created)], ct);
    return Results.Created("/citadel/metrics", new { id = created.Id, accepted = "[REDACTED]", mood = created.Mood.ToString() });
});

app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) =>
    Results.Accepted(value: new { received = envelope.EventId, envelope.EventType }));

app.MapGet("/citadel/sidebar/ui", async (JournalingService journal, CancellationToken ct) =>
{
    var metrics = await journal.GetMetricCardsAsync(ct: ct);
    var prompt = ReflectionPrompts.GetPromptForDate(DateOnly.FromDateTime(DateTime.UtcNow));

    var widgets = new List<SidebarWidgetDto>
    {
        new("jrn-prompt-h", SidebarWidgetKind.Heading, "Today's Reflection"),
        new("jrn-prompt-t", SidebarWidgetKind.Text, prompt)
    };

    foreach (var m in metrics)
    {
        widgets.Add(new SidebarWidgetDto(m.Id, SidebarWidgetKind.Metric, m.Label, m.Value, m.Unit));
    }

    return Results.Ok(new SidebarPanelDto(JournalingService.ModuleId, "Citadel Journal", widgets));
});

app.MapGet("/citadel/sidebar", async (JournalingService journal, CancellationToken ct) =>
{
    var metrics = await journal.GetMetricCardsAsync(ct: ct);
    var prompt = ReflectionPrompts.GetPromptForDate(DateOnly.FromDateTime(DateTime.UtcNow));
    var metricHtml = string.Join("", metrics.Select(m =>
        $"<div style='margin:6px 0;padding:8px;background:#0D111C;border:1px solid #2A324B;border-radius:8px;'><div style='font-size:11px;color:#8B9BB4;'>{System.Net.WebUtility.HtmlEncode(m.Label)}</div><div style='font-size:16px;font-weight:700;color:#38BDF8;'>{System.Net.WebUtility.HtmlEncode(m.Value)}</div></div>"));

    return Results.Content(
        $"<html><body style='background:#050510;color:#E6F1FF;font-family:Inter,sans-serif;padding:16px;'><h3 style='color:#38BDF8;margin-top:0;'>Citadel Journal</h3><p style='font-size:12px;color:#C4B5FD;font-style:italic;'>{System.Net.WebUtility.HtmlEncode(prompt)}</p>{metricHtml}</body></html>",
        "text/html");
});

app.MapGet("/api/journal/dashboard", async (JournalMood? mood, string? search, JournalingService journal, CancellationToken ct) =>
{
    var metrics = await journal.GetMetricCardsAsync(ct: ct);
    var entries = await journal.GetEntriesAsync(mood, search, ct);
    var todayPrompt = ReflectionPrompts.GetPromptForDate(DateOnly.FromDateTime(DateTime.UtcNow));
    return Results.Ok(new
    {
        Metrics = metrics,
        TodayPrompt = todayPrompt,
        AllPrompts = ReflectionPrompts.GetAll(),
        Moods = Enum.GetNames<JournalMood>(),
        Entries = entries
    });
});

app.MapPost("/api/journal/entries", async (SaveJournalEntryRequest req, JournalingService journal, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var created = await journal.CreateEntryAsync(req.Title, req.Content, req.Mood, req.Tags, req.PromptUsed, ct: ct);
    await dispatcher.PublishEventsAsync([JournalingService.BuildEntryCreatedEvent(created)], ct);
    return Results.Created($"/api/journal/entries/{created.Id}", created);
});

app.MapPut("/api/journal/entries/{id}", async (string id, SaveJournalEntryRequest req, JournalingService journal, CancellationToken ct) =>
{
    var updated = await journal.UpdateEntryAsync(id, req.Title, req.Content, req.Mood, req.Tags, ct);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapDelete("/api/journal/entries/{id}", async (string id, JournalingService journal, CancellationToken ct) =>
    await journal.DeleteEntryAsync(id, ct) ? Results.NoContent() : Results.NotFound());

app.Run();

/// <summary>Entry point marker for integration testing.</summary>
public partial class Program;

/// <summary>Request payload for creating or updating a journal entry.</summary>
public sealed record SaveJournalEntryRequest(
    string? Title,
    string Content,
    JournalMood Mood = JournalMood.Calm,
    IReadOnlyList<string>? Tags = null,
    string? PromptUsed = null);
