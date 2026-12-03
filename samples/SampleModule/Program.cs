using System.Collections.Concurrent;
using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
    CitadelJsonOptions.ApplyTo(options.SerializerOptions));

var app = builder.Build();

const string ModuleId = "sample-module";
var tasks = new ConcurrentDictionary<string, CompiledTaskDto>(
    new[]
    {
        new KeyValuePair<string, CompiledTaskDto>(
            "sample-1",
            new CompiledTaskDto("sample-1", ModuleId, "Explore the Citadel Module Contract", false, TaskPriority.Normal, IntentionScope.Daily))
    });

app.MapGet("/citadel/manifest", (HttpContext ctx) =>
{
    var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
    return Results.Ok(new ModuleManifest(
        Id: ModuleId,
        Name: "Sample Reference Module",
        Version: "0.1.0",
        Description: "Minimal 3rd-party reference module implementing Citadel.Contracts.",
        LaunchUrl: baseUrl,
        Capabilities: [ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest],
        DefaultAiTrustTier: AiTrustTier.Off,
        SupportedLocales: ["en-US"]));
});

app.MapGet("/citadel/health", () =>
    Results.Ok(new ModuleHealthDto(ModuleId, "Healthy", DateTimeOffset.UtcNow)));

app.MapGet("/citadel/tasks", () =>
    Results.Ok(tasks.Values.ToArray()));

app.MapPost("/citadel/tasks/{id}/toggle", (string id) =>
{
    if (!tasks.TryGetValue(id, out var existing))
    {
        return Results.NotFound();
    }

    var updated = existing with { IsCompleted = !existing.IsCompleted };
    tasks[id] = updated;
    return Results.Ok(updated);
});

app.MapGet("/citadel/metrics", () =>
{
    var completed = tasks.Values.Count(t => t.IsCompleted);
    return Results.Ok(new[]
    {
        new MetricCardDto(
            Id: "sample-tasks-done",
            ModuleId: ModuleId,
            Label: "Sample Tasks Done",
            Value: $"{completed}/{tasks.Count}",
            Category: MetricCategory.Productivity)
    });
});

app.MapPost("/citadel/ingest", (IngestItemDto item) =>
{
    var id = $"sample-{Guid.NewGuid():N}"[..12];
    var created = new CompiledTaskDto(id, ModuleId, item.RawText, false, item.Priority, IntentionScope.Daily, Tags: item.Tags);
    tasks[id] = created;
    return Results.Created($"/citadel/tasks/{id}", created);
});

var discoveryDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "Citadel",
    "discovery");
var heartbeatPath = Path.Combine(discoveryDir, $"{ModuleId}.json");

app.Lifetime.ApplicationStarted.Register(() =>
{
    var baseUrl = app.Urls.FirstOrDefault() ?? "http://localhost:5000";
    Directory.CreateDirectory(discoveryDir);
    var heartbeat = new
    {
        ModuleId,
        ProcessId = Environment.ProcessId,
        ManifestUrl = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "citadel/manifest"),
        UpdatedUtc = DateTimeOffset.UtcNow
    };
    File.WriteAllText(heartbeatPath, JsonSerializer.Serialize(heartbeat, CitadelJsonOptions.Default));
});

app.Lifetime.ApplicationStopping.Register(() =>
{
    if (File.Exists(heartbeatPath))
    {
        File.Delete(heartbeatPath);
    }
});

app.Run();
