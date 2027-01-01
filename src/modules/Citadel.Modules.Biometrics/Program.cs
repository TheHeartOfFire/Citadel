using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Biometrics.Data;
using Citadel.Modules.Biometrics.Domain;
using Citadel.Modules.Biometrics.Services;
using Citadel.Modules.Sdk;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel");
var dbPath = Path.Combine(appDataDir, "biometrics.db");

builder.Services.AddCitadelModuleDefaults();
builder.Services.AddDbContext<BiometricsDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<BiometricsService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BiometricsDbContext>();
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
    Id: BiometricsService.ModuleId,
    Name: "Citadel Biometrics",
    Version: "0.1.0",
    Description: "Sleep, HRV, resting HR, readiness scoring, and bandwidth guidance.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Metrics, ModuleCapability.Events],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"],
    SidebarUrl: "/citadel/sidebar"));

app.MapGet("/citadel/metrics", async (BiometricsService bio, CancellationToken ct) =>
    Results.Ok(await bio.GetMetricCardsAsync(ct)));

app.MapPost("/citadel/events", (CitadelEventEnvelope envelope) =>
    Results.Accepted(value: new { received = envelope.EventId, envelope.EventType }));

app.MapGet("/citadel/sidebar/ui", async (BiometricsService bio, CancellationToken ct) =>
{
    var metrics = await bio.GetMetricCardsAsync(ct);
    var widgets = new List<SidebarWidgetDto>
    {
        new("bio-h1", SidebarWidgetKind.Heading, "Recovery Telemetry")
    };

    foreach (var m in metrics)
    {
        widgets.Add(new SidebarWidgetDto(m.Id, SidebarWidgetKind.Metric, m.Label, m.Value, m.Unit));
    }

    return Results.Ok(new SidebarPanelDto(BiometricsService.ModuleId, "Citadel Biometrics", widgets));
});

app.MapGet("/citadel/sidebar", async (BiometricsService bio, CancellationToken ct) =>
{
    var metrics = await bio.GetMetricCardsAsync(ct);
    var cards = string.Join("", metrics.Select(m =>
        $"<div style='margin:6px 0;padding:8px;background:#0D111C;border:1px solid #2A324B;border-radius:8px;'><div style='font-size:11px;color:#8B9BB4;'>{System.Net.WebUtility.HtmlEncode(m.Label)}</div><div style='font-size:16px;font-weight:700;color:#38BDF8;'>{System.Net.WebUtility.HtmlEncode(m.Value)} {System.Net.WebUtility.HtmlEncode(m.Unit ?? string.Empty)}</div></div>"));

    return Results.Content(
        $"<html><body style='background:#050510;color:#E6F1FF;font-family:Inter,sans-serif;padding:16px;'><h3 style='color:#38BDF8;margin-top:0;'>Citadel Biometrics</h3>{cards}</body></html>",
        "text/html");
});

app.MapGet("/api/biometrics/dashboard", async (BiometricsService bio, CancellationToken ct) =>
{
    var metrics = await bio.GetMetricCardsAsync(ct);
    var logs = await bio.GetLogsAsync(ct);
    var latest = logs.FirstOrDefault();
    var recommendation = latest is null
        ? "Log today's check-in to get a readiness & bandwidth recommendation."
        : $"Readiness {latest.ReadinessScore}% — Recommended Bandwidth: {RecoveryCalculator.GetBandwidthRecommendation(latest.ReadinessScore)}";

    return Results.Ok(new { Metrics = metrics, Recommendation = recommendation, Logs = logs });
});

app.MapPost("/api/biometrics/logs", async (SaveBiometricLogRequest req, BiometricsService bio, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var created = await bio.LogEntryAsync(
        req.Date,
        req.SleepHours,
        req.HrvMs,
        req.RestingHrBpm,
        req.EnergyLevel,
        req.WeightLbs,
        req.Steps,
        req.Notes,
        ct);
    await dispatcher.PublishEventsAsync([BiometricsService.BuildBiometricLoggedEvent(created)], ct);
    return Results.Created($"/api/biometrics/logs/{created.Id}", created);
});

app.MapPut("/api/biometrics/logs/{id}", async (string id, SaveBiometricLogRequest req, BiometricsService bio, CancellationToken ct) =>
{
    var updated = await bio.UpdateEntryAsync(
        id,
        req.Date ?? DateOnly.FromDateTime(DateTime.UtcNow),
        req.SleepHours,
        req.HrvMs,
        req.RestingHrBpm,
        req.EnergyLevel,
        req.WeightLbs,
        req.Steps,
        req.Notes,
        ct);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapDelete("/api/biometrics/logs/{id}", async (string id, BiometricsService bio, CancellationToken ct) =>
    await bio.DeleteEntryAsync(id, ct) ? Results.NoContent() : Results.NotFound());

app.MapPost("/api/biometrics/sync", async (WatchSyncPayload req, BiometricsService bio, ISpokeDispatcher dispatcher, CancellationToken ct) =>
{
    var date = req.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
    var saved = await bio.UpsertByDateAsync(
        date,
        req.SleepHours,
        req.HrvMs,
        req.RestingHrBpm,
        req.EnergyLevel,
        req.WeightLbs,
        req.Steps,
        req.Notes,
        ct);
    await dispatcher.PublishEventsAsync([BiometricsService.BuildBiometricLoggedEvent(saved)], ct);
    return Results.Ok(new
    {
        saved.Id,
        saved.Date,
        saved.ReadinessScore,
        Bandwidth = RecoveryCalculator.GetBandwidthRecommendation(saved.ReadinessScore)
    });
});

app.MapPost("/api/biometrics/import/samsung-health", async (HttpRequest req, BiometricsService bio, CancellationToken ct) =>
{
    if (!req.HasFormContentType)
    {
        return Results.BadRequest(new { error = "Upload Samsung Health .zip or .csv files using multipart/form-data." });
    }

    var form = await req.ReadFormAsync(ct);
    if (form.Files.Count == 0)
    {
        return Results.BadRequest(new { error = "No files uploaded." });
    }

    var allRecords = new List<SamsungHealthDayRecord>();
    var csvFiles = new List<(string FileName, string Content)>();

    foreach (var file in form.Files)
    {
        if (file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            await using var stream = file.OpenReadStream();
            allRecords.AddRange(SamsungHealthCsvImporter.ParseZip(stream));
        }
        else if (file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            using var reader = new StreamReader(file.OpenReadStream());
            csvFiles.Add((file.FileName, await reader.ReadToEndAsync(ct)));
        }
    }

    if (csvFiles.Count > 0)
    {
        allRecords.AddRange(SamsungHealthCsvImporter.ParseCsvFiles(csvFiles));
    }

    var importedDays = await bio.ImportSamsungHealthRecordsAsync(allRecords, ct);
    return Results.Ok(new { importedDays });
});

app.Run();

/// <summary>Entry point marker for integration testing.</summary>
public partial class Program;

/// <summary>Request payload for creating or updating a biometric check-in.</summary>
public sealed record SaveBiometricLogRequest(
    DateOnly? Date = null,
    double? SleepHours = null,
    int? HrvMs = null,
    int? RestingHrBpm = null,
    int EnergyLevel = 7,
    double? WeightLbs = null,
    int? Steps = null,
    string? Notes = null);

/// <summary>Automated watch sync webhook payload (Home Assistant, Health Connect, Tasker).</summary>
public sealed record WatchSyncPayload(
    DateOnly? Date = null,
    double? SleepHours = null,
    int? HrvMs = null,
    int? RestingHrBpm = null,
    int? EnergyLevel = null,
    double? WeightLbs = null,
    int? Steps = null,
    string? Notes = null);
