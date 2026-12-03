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

            var (leveledUp, updatedSkill) = await AwardSkillXpAsync(skillName, xpAwarded, ct);
            events.Add(new CitadelEventEnvelope(
                Guid.NewGuid(),
                "TaskCompleted",
                ModuleId,
                entity.CompletedUtc!.Value,
                cid,
                JsonSerializer.Serialize(new { entity.Id, entity.Title, Skill = skillName, Xp = xpAwarded }, CitadelJsonOptions.Default)));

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

    /// <summary>Returns all scheduled <see cref="TimeBlock"/>s overlapping the given UTC window.</summary>
    public async Task<IReadOnlyList<TimeBlock>> GetTimeBlocksAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var blocks = await _db.TimeBlocks.AsNoTracking().ToListAsync(ct);
        return blocks
            .Where(b => b.EndUtc >= fromUtc && b.StartUtc <= toUtc)
            .OrderBy(b => b.StartUtc)
            .Select(b => new TimeBlock(b.Id, b.Title, b.StartUtc, b.EndUtc, b.Bandwidth, b.LinkedTaskId))
            .ToArray();
    }

    /// <summary>Creates a scheduled <see cref="TimeBlock"/>.</summary>
    public async Task<TimeBlock> CreateTimeBlockAsync(
        string title,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        BandwidthMode bandwidth = BandwidthMode.Focused,
        string? linkedTaskId = null,
        CancellationToken ct = default)
    {
        var entity = new TimeBlockEntity
        {
            Id = $"blk-{Guid.NewGuid():N}"[..12],
            Title = title.Trim(),
            StartUtc = startUtc,
            EndUtc = endUtc,
            Bandwidth = bandwidth,
            LinkedTaskId = linkedTaskId
        };
        _db.TimeBlocks.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new TimeBlock(entity.Id, entity.Title, entity.StartUtc, entity.EndUtc, entity.Bandwidth, entity.LinkedTaskId);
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
