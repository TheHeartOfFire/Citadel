using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.HoneyDo.Data;
using Citadel.Modules.HoneyDo.Domain;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.HoneyDo.Services;

/// <summary>Result of toggling a <see cref="ChoreItem"/>, including emitted events and optional next recurring chore.</summary>
public sealed record ChoreToggleOutcome(
    ChoreItem Chore,
    IReadOnlyList<CitadelEventEnvelope> EmittedEvents,
    ChoreItem? NextRecurringChore = null);

/// <summary>
/// Manages household chores, recurring resets, Hub projections, Planner sync, and RPG XP events.
/// </summary>
public sealed class HoneyDoService
{
    /// <summary>Canonical Citadel module identifier.</summary>
    public const string ModuleId = "honey-do";

    private readonly HoneyDoDbContext _db;

    /// <summary>Initializes a new <see cref="HoneyDoService"/>.</summary>
    public HoneyDoService(HoneyDoDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    /// <summary>Creates a new household chore.</summary>
    public async Task<ChoreItem> CreateChoreAsync(
        string title,
        string? requestedBy = null,
        string? area = null,
        TaskPriority priority = TaskPriority.Normal,
        bool isLowImpact = true,
        int? recurrenceDays = null,
        DateTimeOffset? dueUtc = null,
        string? skillName = null,
        IReadOnlyList<string>? tags = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var entity = new ChoreEntity
        {
            Id = $"hd-{Guid.NewGuid():N}"[..11],
            Title = title.Trim(),
            RequestedBy = string.IsNullOrWhiteSpace(requestedBy) ? null : requestedBy.Trim(),
            Area = string.IsNullOrWhiteSpace(area) ? null : area.Trim(),
            Priority = priority,
            IsLowImpact = isLowImpact,
            RecurrenceDays = recurrenceDays is > 0 ? recurrenceDays : null,
            DueUtc = dueUtc,
            SkillName = string.IsNullOrWhiteSpace(skillName) ? "Household" : skillName.Trim(),
            TagsJson = JsonSerializer.Serialize(NormalizeTags(tags), CitadelJsonOptions.Default)
        };

        _db.Chores.Add(entity);
        await _db.SaveChangesAsync(ct);
        return ToModel(entity);
    }

    /// <summary>Updates an existing chore's details.</summary>
    public async Task<ChoreItem?> UpdateChoreAsync(
        string id,
        string title,
        string? requestedBy,
        string? area,
        TaskPriority priority,
        bool isLowImpact,
        int? recurrenceDays,
        DateTimeOffset? dueUtc,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var entity = await _db.Chores.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return null;
        }

        entity.Title = title.Trim();
        entity.RequestedBy = string.IsNullOrWhiteSpace(requestedBy) ? null : requestedBy.Trim();
        entity.Area = string.IsNullOrWhiteSpace(area) ? null : area.Trim();
        entity.Priority = priority;
        entity.IsLowImpact = isLowImpact;
        entity.RecurrenceDays = recurrenceDays is > 0 ? recurrenceDays : null;
        entity.DueUtc = dueUtc;

        await _db.SaveChangesAsync(ct);
        return ToModel(entity);
    }

    /// <summary>Deletes a chore by ID.</summary>
    public async Task<bool> DeleteChoreAsync(string id, CancellationToken ct = default)
    {
        var entity = await _db.Chores.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return false;
        }

        _db.Chores.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Returns all chores ordered with incomplete items first.</summary>
    public async Task<IReadOnlyList<ChoreItem>> GetChoresAsync(CancellationToken ct = default)
    {
        var rows = await _db.Chores.AsNoTracking().ToListAsync(ct);
        return rows
            .Select(ToModel)
            .OrderBy(c => c.IsCompleted)
            .ThenByDescending(c => c.Priority)
            .ThenBy(c => c.DueUtc ?? DateTimeOffset.MaxValue)
            .ToArray();
    }

    /// <summary>Toggles chore completion, spawns the next occurrence if recurring, and emits <c>TaskCompleted</c>.</summary>
    public async Task<ChoreToggleOutcome?> ToggleChoreAsync(
        string id,
        string? correlationId = null,
        CancellationToken ct = default)
    {
        var entity = await _db.Chores.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        entity.IsCompleted = !entity.IsCompleted;
        entity.CompletedUtc = entity.IsCompleted ? now : null;

        var events = new List<CitadelEventEnvelope>();
        ChoreItem? nextChore = null;

        if (entity.IsCompleted)
        {
            var cid = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId;
            events.Add(new CitadelEventEnvelope(
                Guid.NewGuid(),
                "TaskCompleted",
                ModuleId,
                now,
                cid,
                JsonSerializer.Serialize(
                    new
                    {
                        entity.Id,
                        entity.Title,
                        Skill = entity.SkillName,
                        entity.Priority,
                        entity.RequestedBy
                    },
                    CitadelJsonOptions.Default)));

            if (entity.RecurrenceDays is > 0)
            {
                var nextDue = (entity.DueUtc ?? now).AddDays(entity.RecurrenceDays.Value);
                if (nextDue <= now)
                {
                    nextDue = now.AddDays(entity.RecurrenceDays.Value);
                }

                var nextEntity = new ChoreEntity
                {
                    Id = $"hd-{Guid.NewGuid():N}"[..11],
                    Title = entity.Title,
                    RequestedBy = entity.RequestedBy,
                    Area = entity.Area,
                    Priority = entity.Priority,
                    IsLowImpact = entity.IsLowImpact,
                    RecurrenceDays = entity.RecurrenceDays,
                    DueUtc = nextDue,
                    SkillName = entity.SkillName,
                    TagsJson = entity.TagsJson
                };
                _db.Chores.Add(nextEntity);
                nextChore = ToModel(nextEntity);
            }
        }

        await _db.SaveChangesAsync(ct);
        return new ChoreToggleOutcome(ToModel(entity), events, nextChore);
    }

    /// <summary>Returns incomplete chores projected to <see cref="CompiledTaskDto"/> for the Hub.</summary>
    public async Task<IReadOnlyList<CompiledTaskDto>> GetCitadelTasksAsync(CancellationToken ct = default)
    {
        var chores = await GetChoresAsync(ct);
        return chores
            .Where(c => !c.IsCompleted)
            .Select(c =>
            {
                var tags = c.IsLowImpact
                    ? c.Tags.Append("low-hanging-fruit").Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                    : c.Tags;

                var label = string.IsNullOrWhiteSpace(c.Area) ? c.Title : $"[{c.Area}] {c.Title}";
                return new CompiledTaskDto(c.Id, ModuleId, label, c.IsCompleted, c.Priority, IntentionScope.Daily, c.DueUtc, tags);
            })
            .ToArray();
    }

    /// <summary>Ingests a quick-capture <see cref="IngestItemDto"/> into Honey-Do.</summary>
    public async Task<ChoreItem> IngestAsync(IngestItemDto item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        var tokens = (item.RawText ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var titleParts = new List<string>();
        var tags = new List<string>(item.Tags ?? []);
        var priority = item.Priority;
        var isLowImpact = true;
        int? recurrenceDays = null;
        string? area = null;

        foreach (var token in tokens)
        {
            if (token.Equals("!high", StringComparison.OrdinalIgnoreCase)) priority = TaskPriority.High;
            else if (token.Equals("!low", StringComparison.OrdinalIgnoreCase)) priority = TaskPriority.Low;
            else if (token.Equals("~daily", StringComparison.OrdinalIgnoreCase)) recurrenceDays = 1;
            else if (token.Equals("~weekly", StringComparison.OrdinalIgnoreCase)) recurrenceDays = 7;
            else if (token.Equals("~focused", StringComparison.OrdinalIgnoreCase)) isLowImpact = false;
            else if (token.StartsWith('@') && token.Length > 1) area = token[1..];
            else if (token.StartsWith('#') && token.Length > 1) tags.Add(token[1..]);
            else titleParts.Add(token);
        }

        var title = string.Join(' ', titleParts).Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            title = (item.RawText ?? string.Empty).Trim();
        }

        return await CreateChoreAsync(title, area: area, priority: priority, isLowImpact: isLowImpact, recurrenceDays: recurrenceDays, tags: tags, ct: ct);
    }

    /// <summary>Builds <see cref="MetricCardDto"/> telemetry cards for the Hub overview.</summary>
    public async Task<IReadOnlyList<MetricCardDto>> GetMetricCardsAsync(CancellationToken ct = default)
    {
        var chores = await _db.Chores.AsNoTracking().ToListAsync(ct);
        var openCount = chores.Count(c => !c.IsCompleted);
        var weekStart = DateTimeOffset.UtcNow.AddDays(-7);
        var doneWeek = chores.Count(c => c.IsCompleted && c.CompletedUtc >= weekStart);
        var recurringCount = chores.Count(c => !c.IsCompleted && c.RecurrenceDays is > 0);

        return
        [
            new MetricCardDto("hd-open", ModuleId, "Open Chores", openCount.ToString(), Category: MetricCategory.Productivity),
            new MetricCardDto("hd-done-week", ModuleId, "Done This Week", doneWeek.ToString(), Category: MetricCategory.Productivity),
            new MetricCardDto("hd-recurring", ModuleId, "Recurring Chores", recurringCount.ToString(), Category: MetricCategory.Custom)
        ];
    }

    /// <summary>Builds an <see cref="IngestItemDto"/> targeting <c>planner</c> for a specific chore.</summary>
    public async Task<IngestItemDto?> BuildPlannerIngestItemAsync(string choreId, CancellationToken ct = default)
    {
        var chore = await _db.Chores.AsNoTracking().FirstOrDefaultAsync(c => c.Id == choreId, ct);
        if (chore is null)
        {
            return null;
        }

        var priorityToken = chore.Priority switch
        {
            TaskPriority.High => " !high",
            TaskPriority.Low => " !low",
            _ => string.Empty
        };
        var tags = (JsonSerializer.Deserialize<string[]>(chore.TagsJson, CitadelJsonOptions.Default) ?? [])
            .Append($"synced-from:{ModuleId}")
            .ToList();
        if (chore.IsLowImpact && !tags.Contains("low-hanging-fruit", StringComparer.OrdinalIgnoreCase))
        {
            tags.Add("low-hanging-fruit");
        }

        var title = string.IsNullOrWhiteSpace(chore.Area) ? chore.Title : $"[{chore.Area}] {chore.Title}";
        return new IngestItemDto($"{title}{priorityToken} +{chore.SkillName} @daily", "planner", chore.Priority, tags);
    }

    /// <summary>Builds <c>ProjectTaskSynced</c> events for all open chores to sync into Planner.</summary>
    public async Task<IReadOnlyList<CitadelEventEnvelope>> BuildPlannerSyncEventsAsync(CancellationToken ct = default)
    {
        var chores = await GetChoresAsync(ct);
        return chores
            .Where(c => !c.IsCompleted)
            .Select(c =>
            {
                var title = string.IsNullOrWhiteSpace(c.Area) ? c.Title : $"[{c.Area}] {c.Title}";
                var tags = c.Tags
                    .Append($"synced-from:{ModuleId}")
                    .Concat(c.IsLowImpact ? ["low-hanging-fruit"] : Array.Empty<string>())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                return new CitadelEventEnvelope(
                    Guid.NewGuid(),
                    "ProjectTaskSynced",
                    ModuleId,
                    DateTimeOffset.UtcNow,
                    Guid.NewGuid().ToString("N"),
                    JsonSerializer.Serialize(
                        new
                        {
                            Title = title,
                            c.Priority,
                            Impact = c.IsLowImpact ? "LowImpact" : "Focused",
                            Skill = c.SkillName,
                            c.DueUtc,
                            Tags = tags
                        },
                        CitadelJsonOptions.Default));
            })
            .ToArray();
    }

    /// <summary>
    /// Handles incoming <c>TaskCompleted</c> events from Planner for chores tagged <c>synced-from:honey-do</c>.
    /// </summary>
    public async Task<bool> HandleExternalEventAsync(CitadelEventEnvelope envelope, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (string.Equals(envelope.SourceModuleId, ModuleId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(envelope.EventType, "TaskCompleted", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(envelope.PayloadJson))
        {
            return false;
        }

        ExternalTaskCompletedPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<ExternalTaskCompletedPayload>(envelope.PayloadJson, CitadelJsonOptions.Default);
        }
        catch
        {
            return false;
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.Title))
        {
            return false;
        }

        var isForUs = string.Equals(payload.SyncedFrom, ModuleId, StringComparison.OrdinalIgnoreCase)
            || (payload.Tags?.Any(t => string.Equals(t, $"synced-from:{ModuleId}", StringComparison.OrdinalIgnoreCase)) ?? false);
        if (!isForUs)
        {
            return false;
        }

        var rawTitle = payload.Title.Trim();
        var choreTitle = rawTitle;
        if (rawTitle.StartsWith('[') && rawTitle.IndexOf("] ", StringComparison.Ordinal) is int closeIdx && closeIdx > 1)
        {
            choreTitle = rawTitle[(closeIdx + 2)..];
        }

        var entity = await _db.Chores.FirstOrDefaultAsync(c => !c.IsCompleted && c.Title == choreTitle, ct);
        if (entity is null)
        {
            return false;
        }

        entity.IsCompleted = true;
        entity.CompletedUtc = envelope.TimestampUtc;
        if (entity.RecurrenceDays is > 0)
        {
            var nextDue = (entity.DueUtc ?? envelope.TimestampUtc).AddDays(entity.RecurrenceDays.Value);
            if (nextDue <= envelope.TimestampUtc)
            {
                nextDue = envelope.TimestampUtc.AddDays(entity.RecurrenceDays.Value);
            }

            _db.Chores.Add(new ChoreEntity
            {
                Id = $"hd-{Guid.NewGuid():N}"[..11],
                Title = entity.Title,
                RequestedBy = entity.RequestedBy,
                Area = entity.Area,
                Priority = entity.Priority,
                IsLowImpact = entity.IsLowImpact,
                RecurrenceDays = entity.RecurrenceDays,
                DueUtc = nextDue,
                SkillName = entity.SkillName,
                TagsJson = entity.TagsJson
            });
        }

        await _db.SaveChangesAsync(ct);
        return true;
    }

    private static ChoreItem ToModel(ChoreEntity e) =>
        new(
            e.Id,
            e.Title,
            e.RequestedBy,
            e.Area,
            e.Priority,
            e.IsLowImpact,
            e.RecurrenceDays,
            e.DueUtc,
            e.IsCompleted,
            e.CompletedUtc,
            e.SkillName,
            JsonSerializer.Deserialize<string[]>(e.TagsJson, CitadelJsonOptions.Default) ?? []);

    private static string[] NormalizeTags(IReadOnlyList<string>? tags) =>
        (tags ?? [])
            .Select(t => t.Trim().TrimStart('#'))
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private sealed record ExternalTaskCompletedPayload(string? Id, string? Title, string? SyncedFrom, IReadOnlyList<string>? Tags);
}
