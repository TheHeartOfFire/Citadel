using System.Collections.Concurrent;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Sdk;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCitadelModuleDefaults();

var app = builder.Build();

const string ModuleId = "sample-module";
var tasks = new ConcurrentDictionary<string, CompiledTaskDto>(
    [
        new KeyValuePair<string, CompiledTaskDto>(
            "sample-1",
            new CompiledTaskDto("sample-1", ModuleId, "Explore the Citadel Module Contract", false, TaskPriority.Normal, IntentionScope.Daily))
    ]);

app.UseCitadelSpoke(new ModuleManifest(
    Id: ModuleId,
    Name: "Sample Reference Module",
    Version: "0.1.0",
    Description: "Minimal 3rd-party reference module implementing Citadel.Contracts.",
    LaunchUrl: string.Empty,
    Capabilities: [ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest],
    DefaultAiTrustTier: AiTrustTier.Off,
    SupportedLocales: ["en-US"]));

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

app.Run();
