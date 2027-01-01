using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Planner.Data;
using Citadel.Modules.Planner.Domain;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Planner.Services;

/// <summary>
/// Application service managing Planner tasks, habits, time blocks, RPG XP, and indefinite history.
/// </summary>
public sealed class PlannerService
{
    /// <summary>Canonical Citadel module identifier.</summary>
    public const string ModuleId = "planner";

    private readonly PlannerDbContext _db;

    /// <summary>Initializes a new <see cref="PlannerService"/>.</summary>
    public PlannerService(PlannerDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    /// <summary>Creates and persists a new <see cref="PlannerTask"/>.</summary>
    public async Task<PlannerTask> CreateTaskAsync(
        string title,
        TaskPriority priority = TaskPriority.Normal,
        IntentionScope scope = IntentionScope.None,
        TaskImpact impact = TaskImpact.Focused,
        string? skillName = null,
        DateTimeOffset? dueUtc = null,
        int radarLeadDays = 0,
        string? blockedByTaskId = null,
        IReadOnlyList<string>? tags = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var entity = new PlannerTaskEntity
        {
            Id = $"pln-{Guid.NewGuid():N}"[..12],
            Title = title.Trim(),
            IsCompleted = false,
            Priority = priority,
            Scope = scope,
            Impact = impact,
            SkillName = string.IsNullOrWhiteSpace(skillName) ? null : skillName.Trim(),
            DueUtc = dueUtc,
            RadarLeadDays = Math.Max(0, radarLeadDays),
            BlockedByTaskId = blockedByTaskId,
            TagsJson = JsonSerializer.Serialize(tags ?? [], CitadelJsonOptions.Default)
        };

        _db.Tasks.Add(entity);
        await _db.SaveChangesAsync(ct);
        return ToModel(entity);
    }

    /// <summary>Returns all tasks stored in <see cref="PlannerDbContext"/>.</summary>
    public async Task<IReadOnlyList<PlannerTask>> GetAllTasksAsync(CancellationToken ct = default)
    {
        var entities = await _db.Tasks.AsNoTracking().ToListAsync(ct);
        return entities.Select(ToModel).ToArray();
    }

    /// <summary>
    /// Returns active on-radar tasks owned by Planner for Hub aggregation,
    /// excluding tasks already projected by another spoke (tagged <c>synced-from:*</c>).
    /// </summary>
    public async Task<IReadOnlyList<PlannerTask>> GetHubProjectedTasksAsync(
        DateTimeOffset? nowUtc = null,
        CancellationToken ct = default)
    {
        var all = await GetAllTasksAsync(ct);
        var radar = RadarFilter.GetActiveRadar(all, nowUtc ?? DateTimeOffset.UtcNow);
        return radar
            .Where(t => t.Tags is null || !t.Tags.Any(tag => tag.StartsWith("synced-from:", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    /// <summary>
    /// Toggles task completion (supporting optional <paramref name="completedAtUtc"/> backdating),
    /// awards RPG XP to the task's skill, and builds emitted <see cref="CitadelEventEnvelope"/>s.
    /// </summary>
    public async Task<TaskToggleOutcome?> ToggleTaskAsync(
        string taskId,
        string? correlationId = null,
        DateTimeOffset? completedAtUtc = null,
        CancellationToken ct = default)
    {
        var entity = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (entity is null)
        {
            return null;
        }

        var cid = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId;
        var events = new List<CitadelEventEnvelope>();
        var xpAwarded = 0;

        entity.IsCompleted = !entity.IsCompleted;
        entity.CompletedUtc = entity.IsCompleted ? (completedAtUtc ?? DateTimeOffset.UtcNow) : null;

        if (entity.IsCompleted)
        {
            xpAwarded = XpCalculator.CalculateTaskXp(entity.Priority);
            var skillName = string.IsNullOrWhiteSpace(entity.SkillName) ? "General" : entity.SkillName;
            var tags = JsonSerializer.Deserialize<string[]>(entity.TagsJson, CitadelJsonOptions.Default) ?? [];
            var syncedFrom = tags
                .FirstOrDefault(t => t.StartsWith("synced-from:", StringComparison.OrdinalIgnoreCase))?["synced-from:".Length..];

            var (leveledUp, updatedSkill) = await AwardSkillXpAsync(skillName, xpAwarded, ct);
            events.Add(new CitadelEventEnvelope(
                Guid.NewGuid(),
                "TaskCompleted",
                ModuleId,
                entity.CompletedUtc!.Value,
                cid,
                JsonSerializer.Serialize(
                    new { entity.Id, entity.Title, Skill = skillName, Xp = xpAwarded, SyncedFrom = syncedFrom, Tags = tags },
                    CitadelJsonOptions.Default)));

            if (leveledUp)
            {
                events.Add(new CitadelEventEnvelope(
                    Guid.NewGuid(),
                    "SkillLeveledUp",
                    ModuleId,
                    entity.CompletedUtc!.Value,
                    cid,
                    JsonSerializer.Serialize(updatedSkill, CitadelJsonOptions.Default)));
            }

            if (entity.DueUtc.HasValue)
            {
                var allEntities = await _db.Tasks.ToListAsync(ct);
                var shifted = SequentialScheduleShifter.ShiftDownstream(allEntities.Select(ToModel), ToModel(entity));
                var shiftedLookup = shifted.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
                foreach (var candidate in allEntities)
                {
                    if (shiftedLookup.TryGetValue(candidate.Id, out var updated) && candidate.DueUtc != updated.DueUtc)
                    {
                        candidate.DueUtc = updated.DueUtc;
                    }
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        return new TaskToggleOutcome(ToModel(entity), xpAwarded, events);
    }

    /// <summary>Returns all scheduled <see cref="TimeBlock"/>s overlapping the given UTC window, expanding recurrences.</summary>
    public async Task<IReadOnlyList<TimeBlock>> GetTimeBlocksAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var blocks = await _db.TimeBlocks.AsNoTracking().ToListAsync(ct);
        return blocks
            .Select(b => new TimeBlock(b.Id, b.Title, b.StartUtc, b.EndUtc, b.Bandwidth, b.LinkedTaskId, b.Recurrence))
            .SelectMany(b => b.ExpandOccurrences(fromUtc, toUtc))
            .OrderBy(b => b.StartUtc)
            .ToArray();
    }

    /// <summary>Creates a scheduled <see cref="TimeBlock"/>.</summary>
    public async Task<TimeBlock> CreateTimeBlockAsync(
        string title,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        BandwidthMode bandwidth = BandwidthMode.Focused,
        string? linkedTaskId = null,
        RecurrencePattern recurrence = RecurrencePattern.None,
        CancellationToken ct = default)
    {
        var entity = new TimeBlockEntity
        {
            Id = $"blk-{Guid.NewGuid():N}"[..12],
            Title = title.Trim(),
            StartUtc = startUtc,
            EndUtc = endUtc,
            Bandwidth = bandwidth,
            LinkedTaskId = linkedTaskId,
            Recurrence = recurrence
        };
        _db.TimeBlocks.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new TimeBlock(entity.Id, entity.Title, entity.StartUtc, entity.EndUtc, entity.Bandwidth, entity.LinkedTaskId, entity.Recurrence);
    }

    /// <summary>Updates an existing scheduled <see cref="TimeBlock"/>.</summary>
    public async Task<TimeBlock?> UpdateTimeBlockAsync(
        string blockId,
        string title,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        BandwidthMode bandwidth,
        RecurrencePattern recurrence,
        CancellationToken ct = default)
    {
        var entity = await _db.TimeBlocks.FirstOrDefaultAsync(b => b.Id == blockId, ct);
        if (entity is null)
        {
            return null;
        }

        entity.Title = title.Trim();
        entity.StartUtc = startUtc;
        entity.EndUtc = endUtc;
        entity.Bandwidth = bandwidth;
        entity.Recurrence = recurrence;
        await _db.SaveChangesAsync(ct);
        return new TimeBlock(entity.Id, entity.Title, entity.StartUtc, entity.EndUtc, entity.Bandwidth, entity.LinkedTaskId, entity.Recurrence);
    }

    /// <summary>Deletes a scheduled <see cref="TimeBlock"/> by ID.</summary>
    public async Task<bool> DeleteTimeBlockAsync(string blockId, CancellationToken ct = default)
    {
        var entity = await _db.TimeBlocks.FirstOrDefaultAsync(b => b.Id == blockId, ct);
        if (entity is null)
        {
            return false;
        }

        _db.TimeBlocks.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Returns all tracked RPG <see cref="SkillProgress"/> records.</summary>
    public async Task<IReadOnlyList<SkillProgress>> GetSkillsAsync(CancellationToken ct = default)
    {
        var entities = await _db.Skills.AsNoTracking().ToListAsync(ct);
        return entities
            .Select(s => new SkillProgress(s.Name, s.TotalXp))
            .OrderByDescending(s => s.TotalXp)
            .ToArray();
    }

    /// <summary>Builds the dedicated RPG character sheet summary including skill bars and recent quest log.</summary>
    public async Task<RpgProfileSummary> GetRpgProfileAsync(CancellationToken ct = default)
    {
        var skills = await GetSkillsAsync(ct);
        var habits = await _db.Habits.AsNoTracking().ToListAsync(ct);
        var completedTasks = await _db.Tasks.AsNoTracking()
            .Where(t => t.IsCompleted && t.CompletedUtc != null)
            .ToListAsync(ct);

        var skillViews = skills.Select(s =>
        {
            var floorXp = (s.Level - 1) * (s.Level - 1) * 50;
            var nextXp = s.Level * s.Level * 50;
            var span = Math.Max(1, nextXp - floorXp);
            var pct = Math.Clamp((int)Math.Round(((double)(s.TotalXp - floorXp) / span) * 100), 0, 100);
            return new RpgSkillView(s.Name, s.TotalXp, s.Level, floorXp, nextXp, Math.Max(0, nextXp - s.TotalXp), pct);
        }).ToArray();

        var recentQuests = completedTasks
            .OrderByDescending(t => t.CompletedUtc)
            .Take(10)
            .Select(t => new RecentQuestEntry(
                t.Id,
                t.Title,
                string.IsNullOrWhiteSpace(t.SkillName) ? "General" : t.SkillName,
                t.Priority,
                XpCalculator.CalculateTaskXp(t.Priority),
                t.CompletedUtc!.Value))
            .ToArray();

        return new RpgProfileSummary(
            TotalLevel: Math.Max(1, skillViews.Sum(s => s.Level)),
            TotalXp: skillViews.Sum(s => s.TotalXp),
            BestStreakDays: habits.Count > 0 ? habits.Max(h => h.BestStreak) : 0,
            Skills: skillViews,
            RecentQuests: recentQuests);
    }

    /// <summary>Builds <see cref="MetricCardDto"/> telemetry cards for the Hub overview.</summary>
    public async Task<IReadOnlyList<MetricCardDto>> GetMetricCardsAsync(CancellationToken ct = default)
    {
        var tasks = await _db.Tasks.AsNoTracking().ToListAsync(ct);
        var habits = await _db.Habits.AsNoTracking().ToListAsync(ct);
        var skills = await _db.Skills.AsNoTracking().ToListAsync(ct);

        var today = DateTimeOffset.UtcNow.Date;
        var doneToday = tasks.Count(t => t.IsCompleted && t.CompletedUtc?.UtcDateTime.Date == today);
        var topStreak = habits.Count > 0 ? habits.Max(h => h.CurrentStreak) : 0;
        var totalXp = skills.Sum(s => s.TotalXp);
        var totalLevels = skills.Sum(s => new SkillProgress(s.Name, s.TotalXp).Level);

        return
        [
            new MetricCardDto("planner-tasks-today", ModuleId, "Tasks Done Today", doneToday.ToString(), Category: MetricCategory.Productivity),
            new MetricCardDto("planner-habit-streak", ModuleId, "Best Active Streak", topStreak.ToString(), "days", Category: MetricCategory.Productivity),
            new MetricCardDto("planner-rpg-xp", ModuleId, "RPG XP (Levels)", $"{totalXp} XP", $"Lv {Math.Max(1, totalLevels)}", Category: MetricCategory.Custom)
        ];
    }

    /// <summary>Creates and persists a concurrent <see cref="ProjectTrack"/>.</summary>
    public async Task<ProjectTrack> AddProjectAsync(
        string name,
        int rotationOrder = 1,
        DateTimeOffset? hardDeadlineUtc = null,
        int deadlineLeadDays = 14,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var entity = new ProjectTrackEntity
        {
            Id = $"prj-{Guid.NewGuid():N}"[..12],
            Name = name.Trim(),
            RotationOrder = rotationOrder,
            HardDeadlineUtc = hardDeadlineUtc,
            DeadlineLeadDays = Math.Max(0, deadlineLeadDays)
        };
        _db.Projects.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new ProjectTrack(entity.Id, entity.Name, entity.RotationOrder, entity.LastFocusedUtc, entity.HardDeadlineUtc, entity.DeadlineLeadDays, entity.IsCompleted);
    }

    /// <summary>Evaluates which project currently holds focus using <see cref="ProjectRotationEngine"/>.</summary>
    public async Task<ProjectFocusDecision> GetProjectFocusAsync(DateTimeOffset? nowUtc = null, CancellationToken ct = default)
    {
        var entities = await _db.Projects.AsNoTracking().ToListAsync(ct);
        var tracks = entities.Select(e =>
            new ProjectTrack(e.Id, e.Name, e.RotationOrder, e.LastFocusedUtc, e.HardDeadlineUtc, e.DeadlineLeadDays, e.IsCompleted));
        return ProjectRotationEngine.SelectFocus(tracks, nowUtc ?? DateTimeOffset.UtcNow);
    }

    /// <summary>Records when a project was last focused so rotation advances cleanly.</summary>
    public async Task<bool> MarkProjectFocusedAsync(string projectId, DateTimeOffset? focusedAtUtc = null, CancellationToken ct = default)
    {
        var entity = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (entity is null)
        {
            return false;
        }

        entity.LastFocusedUtc = focusedAtUtc ?? DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Creates a daily <see cref="Habit"/>.</summary>
    public async Task<Habit> CreateHabitAsync(string title, string? skillName = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var entity = new HabitEntity
        {
            Id = $"hab-{Guid.NewGuid():N}"[..12],
            Title = title.Trim(),
            SkillName = string.IsNullOrWhiteSpace(skillName) ? null : skillName.Trim()
        };
        _db.Habits.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new Habit(entity.Id, entity.Title, entity.SkillName, entity.CurrentStreak, entity.BestStreak, entity.LastCompletedDate);
    }

    /// <summary>Returns all tracked <see cref="Habit"/>s.</summary>
    public async Task<IReadOnlyList<Habit>> GetHabitsAsync(CancellationToken ct = default)
    {
        var entities = await _db.Habits.AsNoTracking().ToListAsync(ct);
        return entities
            .Select(e => new Habit(e.Id, e.Title, e.SkillName, e.CurrentStreak, e.BestStreak, e.LastCompletedDate))
            .ToArray();
    }

    /// <summary>Records a daily check-in for a habit and awards streak-scaled RPG XP.</summary>
    public async Task<Habit?> CheckInHabitAsync(string habitId, DateOnly? date = null, CancellationToken ct = default)
    {
        var entity = await _db.Habits.FirstOrDefaultAsync(h => h.Id == habitId, ct);
        if (entity is null)
        {
            return null;
        }

        var checkInDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var before = new Habit(entity.Id, entity.Title, entity.SkillName, entity.CurrentStreak, entity.BestStreak, entity.LastCompletedDate);
        var after = before.RecordCheckIn(checkInDate);

        if (after.LastCompletedDate != before.LastCompletedDate)
        {
            entity.CurrentStreak = after.CurrentStreak;
            entity.BestStreak = after.BestStreak;
            entity.LastCompletedDate = after.LastCompletedDate;

            var xp = XpCalculator.CalculateTaskXp(TaskPriority.Normal, after.CurrentStreak);
            var skillName = string.IsNullOrWhiteSpace(entity.SkillName) ? "Discipline" : entity.SkillName;
            await AwardSkillXpAsync(skillName, xp, ct);
            await _db.SaveChangesAsync(ct);
        }

        return after;
    }

    /// <summary>Returns indefinite historical completions and skill totals within [<paramref name="fromUtc"/>, <paramref name="toUtc"/>].</summary>
    public async Task<PlannerHistorySummary> GetHistorySummaryAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var tasks = await _db.Tasks.AsNoTracking().Where(t => t.IsCompleted && t.CompletedUtc != null).ToListAsync(ct);
        var completedInRange = tasks
            .Where(t => t.CompletedUtc >= fromUtc && t.CompletedUtc <= toUtc)
            .OrderByDescending(t => t.CompletedUtc)
            .Select(ToModel)
            .ToArray();

        var skills = (await _db.Skills.AsNoTracking().ToListAsync(ct))
            .Select(s => new SkillProgress(s.Name, s.TotalXp))
            .OrderByDescending(s => s.TotalXp)
            .ToArray();

        return new PlannerHistorySummary(
            fromUtc,
            toUtc,
            completedInRange.Length,
            skills.Sum(s => s.TotalXp),
            skills,
            completedInRange);
    }

    /// <summary>
    /// Handles an incoming cross-module <see cref="CitadelEventEnvelope"/> idempotently:
    /// awards RPG XP on <c>TaskCompleted</c> and syncs <c>ProjectCreated</c>/<c>ProjectUpdated</c>/<c>ProjectDeleted</c>.
    /// </summary>
    /// <returns><see langword="true"/> if the event was newly processed; <see langword="false"/> if duplicate.</returns>
    public async Task<bool> HandleExternalEventAsync(CitadelEventEnvelope envelope, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (string.Equals(envelope.SourceModuleId, ModuleId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var alreadyProcessed = await _db.ProcessedEvents.AnyAsync(e => e.EventId == envelope.EventId, ct);
        if (alreadyProcessed)
        {
            return false;
        }

        _db.ProcessedEvents.Add(new ProcessedEventEntity
        {
            EventId = envelope.EventId,
            EventType = envelope.EventType,
            ProcessedUtc = DateTimeOffset.UtcNow
        });

        switch (envelope.EventType)
        {
            case "TaskCompleted":
                await HandleExternalTaskCompletedAsync(envelope.PayloadJson, envelope.TimestampUtc, ct);
                break;
            case "ProjectCreated":
            case "ProjectUpdated":
                await UpsertProjectTrackFromEventAsync(envelope.PayloadJson, ct);
                break;
            case "ProjectDeleted":
                await DeleteProjectTrackFromEventAsync(envelope.PayloadJson, ct);
                break;
            case "ProjectTaskSynced":
                await UpsertTaskFromEventAsync(envelope.PayloadJson, ct);
                break;
        }

        await _db.SaveChangesAsync(ct);
        return true;
    }

    private async Task HandleExternalTaskCompletedAsync(string? payloadJson, DateTimeOffset timestampUtc, CancellationToken ct)
    {
        var payload = TryDeserialize<ExternalTaskCompletedPayload>(payloadJson);
        var skillName = string.IsNullOrWhiteSpace(payload?.Skill) ? "Craft" : payload.Skill.Trim();
        var priority = payload?.Priority ?? TaskPriority.Normal;
        var xp = XpCalculator.CalculateTaskXp(priority);

        await AwardSkillXpAsync(skillName, xp, ct);

        if (!string.IsNullOrWhiteSpace(payload?.ProjectId))
        {
            var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == payload.ProjectId, ct);
            if (project is not null)
            {
                project.LastFocusedUtc = timestampUtc;
            }
        }

        if (!string.IsNullOrWhiteSpace(payload?.Title))
        {
            var suffix = $"] {payload.Title.Trim()}";
            var syncedCandidates = await _db.Tasks
                .Where(t => !t.IsCompleted && (t.Title == payload.Title.Trim() || t.Title.EndsWith(suffix)))
                .ToListAsync(ct);

            foreach (var candidate in syncedCandidates)
            {
                var tags = JsonSerializer.Deserialize<string[]>(candidate.TagsJson, CitadelJsonOptions.Default) ?? [];
                if (tags.Any(tag => tag.StartsWith("synced-from:", StringComparison.OrdinalIgnoreCase)))
                {
                    candidate.IsCompleted = true;
                    candidate.CompletedUtc = timestampUtc;
                }
            }
        }
    }

    private async Task UpsertProjectTrackFromEventAsync(string? payloadJson, CancellationToken ct)
    {
        var payload = TryDeserialize<ExternalProjectPayload>(payloadJson);
        if (payload is null || string.IsNullOrWhiteSpace(payload.Id) || string.IsNullOrWhiteSpace(payload.Name))
        {
            return;
        }

        var existing = await _db.Projects.FirstOrDefaultAsync(p => p.Id == payload.Id, ct);
        if (existing is null)
        {
            var nextOrder = (await _db.Projects.CountAsync(ct)) + 1;
            _db.Projects.Add(new ProjectTrackEntity
            {
                Id = payload.Id,
                Name = payload.Name.Trim(),
                RotationOrder = nextOrder,
                HardDeadlineUtc = payload.TargetDateUtc,
                DeadlineLeadDays = 14,
                IsCompleted = payload.IsCompleted
            });
        }
        else
        {
            existing.Name = payload.Name.Trim();
            existing.HardDeadlineUtc = payload.TargetDateUtc ?? existing.HardDeadlineUtc;
            existing.IsCompleted = payload.IsCompleted;
        }
    }

    private async Task DeleteProjectTrackFromEventAsync(string? payloadJson, CancellationToken ct)
    {
        var payload = TryDeserialize<ExternalProjectPayload>(payloadJson);
        if (payload is null || string.IsNullOrWhiteSpace(payload.Id))
        {
            return;
        }

        var existing = await _db.Projects.FirstOrDefaultAsync(p => p.Id == payload.Id, ct);
        if (existing is not null)
        {
            _db.Projects.Remove(existing);
        }
    }

    private static T? TryDeserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, CitadelJsonOptions.Default);
        }
        catch
        {
            return default;
        }
    }

    private async Task UpsertTaskFromEventAsync(string? payloadJson, CancellationToken ct)
    {
        var payload = TryDeserialize<ExternalTaskSyncedPayload>(payloadJson);
        if (payload is null || string.IsNullOrWhiteSpace(payload.Title))
        {
            return;
        }

        var title = payload.Title.Trim();
        var existing = await _db.Tasks.FirstOrDefaultAsync(t => !t.IsCompleted && t.Title == title, ct);
        if (existing is not null)
        {
            if (payload.Tags is { Count: > 0 })
            {
                var currentTags = JsonSerializer.Deserialize<string[]>(existing.TagsJson, CitadelJsonOptions.Default) ?? [];
                var merged = currentTags.Concat(payload.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                existing.TagsJson = JsonSerializer.Serialize(merged, CitadelJsonOptions.Default);
            }

            return;
        }

        await CreateTaskAsync(
            title,
            payload.Priority ?? TaskPriority.Normal,
            IntentionScope.Weekly,
            payload.Impact ?? TaskImpact.Focused,
            payload.Skill,
            payload.DueUtc,
            tags: payload.Tags,
            ct: ct);
    }

    private sealed record ExternalTaskCompletedPayload(string? Id, string? Title, string? Skill, TaskPriority? Priority, string? ProjectId);
    private sealed record ExternalProjectPayload(string? Id, string? Name, DateTimeOffset? TargetDateUtc, bool IsCompleted);
    private sealed record ExternalTaskSyncedPayload(string? Title, TaskPriority? Priority, TaskImpact? Impact, string? Skill, DateTimeOffset? DueUtc, IReadOnlyList<string>? Tags);

    private async Task<(bool LeveledUp, SkillProgress Progress)> AwardSkillXpAsync(string skillName, int xp, CancellationToken ct)
    {
        var entity = await _db.Skills.FirstOrDefaultAsync(s => s.Name == skillName, ct);
        if (entity is null)
        {
            entity = new SkillEntity { Name = skillName, TotalXp = 0 };
            _db.Skills.Add(entity);
        }

        var before = new SkillProgress(entity.Name, entity.TotalXp);
        var after = before.AddXp(xp);
        entity.TotalXp = after.TotalXp;
        return (after.Level > before.Level, after);
    }

    private static PlannerTask ToModel(PlannerTaskEntity entity) =>
        new(
            Id: entity.Id,
            Title: entity.Title,
            IsCompleted: entity.IsCompleted,
            Priority: entity.Priority,
            Scope: entity.Scope,
            Impact: entity.Impact,
            SkillName: entity.SkillName,
            DueUtc: entity.DueUtc,
            RadarLeadDays: entity.RadarLeadDays,
            ScheduledStartUtc: entity.ScheduledStartUtc,
            ScheduledEndUtc: entity.ScheduledEndUtc,
            CompletedUtc: entity.CompletedUtc,
            BlockedByTaskId: entity.BlockedByTaskId,
            Tags: JsonSerializer.Deserialize<string[]>(entity.TagsJson, CitadelJsonOptions.Default) ?? []);
}
