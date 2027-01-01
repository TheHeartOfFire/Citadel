using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.ProjectMgmt.Data;
using Citadel.Modules.ProjectMgmt.Domain;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.ProjectMgmt.Services;

/// <summary>Result of toggling a <see cref="ProjectTask"/>, including emitted cross-module events.</summary>
public sealed record ProjectToggleOutcome(
    ProjectTask Task,
    IReadOnlyList<CitadelEventEnvelope> EmittedEvents);

/// <summary>
/// Manages projects, phases, sequential/async tasks, Hub projections, and quick-capture ingest.
/// </summary>
public sealed class ProjectMgmtService
{
    /// <summary>Canonical Citadel module identifier.</summary>
    public const string ModuleId = "project-mgmt";

    private readonly ProjectMgmtDbContext _db;

    /// <summary>Initializes a new <see cref="ProjectMgmtService"/>.</summary>
    public ProjectMgmtService(ProjectMgmtDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    /// <summary>Creates a new project with a default initial phase if none exist.</summary>
    public async Task<ProjectItem> CreateProjectAsync(string name, string? description = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var entity = new ProjectEntity
        {
            Id = $"prj-{Guid.NewGuid():N}"[..12],
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };
        _db.Projects.Add(entity);
        _db.Phases.Add(new PhaseEntity
        {
            Id = $"phs-{Guid.NewGuid():N}"[..12],
            ProjectId = entity.Id,
            Name = "Phase 1: Foundation",
            OrderIndex = 1
        });
        await _db.SaveChangesAsync(ct);
        return new ProjectItem(entity.Id, entity.Name, entity.Description, entity.IsActive, entity.IsCompleted);
    }

    /// <summary>Updates a project's name and description.</summary>
    public async Task<ProjectItem?> UpdateProjectAsync(
        string projectId,
        string name,
        string? description,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var entity = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (entity is null)
        {
            return null;
        }

        entity.Name = name.Trim();
        entity.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        await _db.SaveChangesAsync(ct);
        return new ProjectItem(entity.Id, entity.Name, entity.Description, entity.IsActive, entity.IsCompleted);
    }

    /// <summary>Deletes a project and all of its phases and tasks.</summary>
    public async Task<bool> DeleteProjectAsync(string projectId, CancellationToken ct = default)
    {
        var entity = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (entity is null)
        {
            return false;
        }

        var phaseIds = await _db.Phases
            .Where(ph => ph.ProjectId == projectId)
            .Select(ph => ph.Id)
            .ToListAsync(ct);

        if (phaseIds.Count > 0)
        {
            var tasks = await _db.Tasks.Where(t => phaseIds.Contains(t.PhaseId)).ToListAsync(ct);
            _db.Tasks.RemoveRange(tasks);

            var phases = await _db.Phases.Where(ph => ph.ProjectId == projectId).ToListAsync(ct);
            _db.Phases.RemoveRange(phases);
        }

        _db.Projects.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Adds a new phase to an existing project.</summary>
    public async Task<ProjectPhase> AddPhaseAsync(
        string projectId,
        string name,
        DateTimeOffset? targetDateUtc = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var nextOrder = (await _db.Phases.Where(p => p.ProjectId == projectId).CountAsync(ct)) + 1;
        var entity = new PhaseEntity
        {
            Id = $"phs-{Guid.NewGuid():N}"[..12],
            ProjectId = projectId,
            Name = name.Trim(),
            OrderIndex = nextOrder,
            TargetDateUtc = targetDateUtc
        };
        _db.Phases.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new ProjectPhase(entity.Id, entity.ProjectId, entity.Name, entity.OrderIndex, entity.TargetDateUtc);
    }

    /// <summary>Adds a task to a phase.</summary>
    public async Task<ProjectTask> AddTaskAsync(
        string phaseId,
        string title,
        ProjectExecutionMode mode = ProjectExecutionMode.Sequential,
        TaskPriority priority = TaskPriority.Normal,
        string? skillName = null,
        IReadOnlyList<string>? tags = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var nextOrder = (await _db.Tasks.Where(t => t.PhaseId == phaseId).CountAsync(ct)) + 1;
        var entity = new ProjectTaskEntity
        {
            Id = $"ptk-{Guid.NewGuid():N}"[..12],
            PhaseId = phaseId,
            Title = title.Trim(),
            ExecutionMode = mode,
            OrderIndex = nextOrder,
            Priority = priority,
            SkillName = string.IsNullOrWhiteSpace(skillName) ? null : skillName.Trim(),
            TagsJson = JsonSerializer.Serialize(tags ?? [], CitadelJsonOptions.Default)
        };
        _db.Tasks.Add(entity);
        await _db.SaveChangesAsync(ct);
        return ToModel(entity);
    }

    /// <summary>Returns all projects, phases, and tasks for dashboard rendering.</summary>
    public async Task<(IReadOnlyList<ProjectItem> Projects, IReadOnlyList<ProjectPhase> Phases, IReadOnlyList<ProjectTask> Tasks)> GetSnapshotAsync(
        CancellationToken ct = default)
    {
        var projects = (await _db.Projects.AsNoTracking().ToListAsync(ct))
            .Select(p => new ProjectItem(p.Id, p.Name, p.Description, p.IsActive, p.IsCompleted))
            .ToArray();
        var phases = (await _db.Phases.AsNoTracking().ToListAsync(ct))
            .OrderBy(p => p.OrderIndex)
            .Select(p => new ProjectPhase(p.Id, p.ProjectId, p.Name, p.OrderIndex, p.TargetDateUtc))
            .ToArray();
        var tasks = (await _db.Tasks.AsNoTracking().ToListAsync(ct))
            .OrderBy(t => t.OrderIndex)
            .Select(ToModel)
            .ToArray();

        return (projects, phases, tasks);
    }

    /// <summary>Returns active-phase unblocked tasks projected to <see cref="CompiledTaskDto"/>.</summary>
    public async Task<IReadOnlyList<CompiledTaskDto>> GetUnblockedCitadelTasksAsync(CancellationToken ct = default)
    {
        var (projects, phases, tasks) = await GetSnapshotAsync(ct);
        var result = new List<CompiledTaskDto>();

        foreach (var project in projects.Where(p => p.IsActive && !p.IsCompleted))
        {
            var projPhases = phases.Where(ph => ph.ProjectId == project.Id).ToArray();
            var activePhase = PhasePipelineEngine.GetActivePhase(projPhases, tasks);
            if (activePhase is null)
            {
                continue;
            }

            foreach (var t in PhasePipelineEngine.GetUnblockedTasks(activePhase.Id, tasks))
            {
                var tags = t.ExecutionMode == ProjectExecutionMode.Async
                    ? t.Tags!.Append("low-hanging-fruit").Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                    : t.Tags;

                result.Add(new CompiledTaskDto(
                    t.Id,
                    ModuleId,
                    $"[{project.Name}] {t.Title}",
                    t.IsCompleted,
                    t.Priority,
                    IntentionScope.Weekly,
                    activePhase.TargetDateUtc,
                    tags));
            }
        }

        return result;
    }

    /// <summary>Toggles task completion and emits <c>TaskCompleted</c> / <c>PhaseCompleted</c> events.</summary>
    public async Task<ProjectToggleOutcome?> ToggleTaskAsync(
        string taskId,
        string? correlationId = null,
        CancellationToken ct = default)
    {
        var entity = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (entity is null)
        {
            return null;
        }

        entity.IsCompleted = !entity.IsCompleted;
        await _db.SaveChangesAsync(ct);

        var cid = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId;
        var events = new List<CitadelEventEnvelope>();

        if (entity.IsCompleted)
        {
            var projectId = await _db.Phases
                .Where(ph => ph.Id == entity.PhaseId)
                .Select(ph => ph.ProjectId)
                .FirstOrDefaultAsync(ct);

            events.Add(new CitadelEventEnvelope(
                Guid.NewGuid(),
                "TaskCompleted",
                ModuleId,
                DateTimeOffset.UtcNow,
                cid,
                JsonSerializer.Serialize(
                    new
                    {
                        entity.Id,
                        entity.Title,
                        Skill = entity.SkillName ?? "Craft",
                        entity.Priority,
                        ProjectId = projectId
                    },
                    CitadelJsonOptions.Default)));

            var phaseComplete = !await _db.Tasks.AnyAsync(t => t.PhaseId == entity.PhaseId && !t.IsCompleted, ct);
            if (phaseComplete)
            {
                events.Add(new CitadelEventEnvelope(
                    Guid.NewGuid(),
                    "PhaseCompleted",
                    ModuleId,
                    DateTimeOffset.UtcNow,
                    cid,
                    JsonSerializer.Serialize(new { entity.PhaseId }, CitadelJsonOptions.Default)));
            }
        }

        return new ProjectToggleOutcome(ToModel(entity), events);
    }

    /// <summary>Routes an <see cref="IngestItemDto"/> into the active project's active phase.</summary>
    public async Task<ProjectTask> IngestAsync(IngestItemDto item, CancellationToken ct = default)
    {
        var (projects, phases, tasks) = await GetSnapshotAsync(ct);
        var activeProject = projects.FirstOrDefault(p => p.IsActive && !p.IsCompleted)
            ?? await CreateProjectAsync("Inbox Project", ct: ct);

        if (phases.All(ph => ph.ProjectId != activeProject.Id))
        {
            (_, phases, tasks) = await GetSnapshotAsync(ct);
        }

        var activePhase = PhasePipelineEngine.GetActivePhase(phases.Where(p => p.ProjectId == activeProject.Id), tasks)
            ?? await AddPhaseAsync(activeProject.Id, "Phase 1: Foundation", ct: ct);

        var parsed = ProjectQuickCaptureParser.Parse(item);
        return await AddTaskAsync(activePhase.Id, parsed.Title, parsed.ExecutionMode, parsed.Priority, parsed.SkillName, parsed.Tags, ct);
    }

    /// <summary>Builds <see cref="MetricCardDto"/> telemetry cards for the Hub overview.</summary>
    public async Task<IReadOnlyList<MetricCardDto>> GetMetricCardsAsync(CancellationToken ct = default)
    {
        var (projects, phases, tasks) = await GetSnapshotAsync(ct);
        var activeProjects = projects.Where(p => p.IsActive && !p.IsCompleted).ToArray();
        var unblocked = await GetUnblockedCitadelTasksAsync(ct);

        var primaryProject = activeProjects.FirstOrDefault();
        var activePhase = primaryProject is null
            ? null
            : PhasePipelineEngine.GetActivePhase(phases.Where(p => p.ProjectId == primaryProject.Id), tasks);
        var phasePct = activePhase is null ? 0 : PhasePipelineEngine.GetPhaseProgressPercent(activePhase.Id, tasks);

        return
        [
            new MetricCardDto("pm-active-projects", ModuleId, "Active Projects", activeProjects.Length.ToString(), Category: MetricCategory.Productivity),
            new MetricCardDto("pm-phase-progress", ModuleId, "Active Phase Progress", $"{phasePct}%", activePhase?.Name, Category: MetricCategory.Productivity),
            new MetricCardDto("pm-unblocked", ModuleId, "Unblocked Tasks", unblocked.Count.ToString(), Category: MetricCategory.Productivity)
        ];
    }

    /// <summary>Builds a <see cref="CitadelEventEnvelope"/> for project lifecycle synchronization.</summary>
    public static CitadelEventEnvelope BuildProjectEvent(
        string eventType,
        string projectId,
        string name,
        bool isCompleted = false,
        string? correlationId = null) =>
        new(
            Guid.NewGuid(),
            eventType,
            ModuleId,
            DateTimeOffset.UtcNow,
            string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId,
            JsonSerializer.Serialize(new { Id = projectId, Name = name, IsCompleted = isCompleted }, CitadelJsonOptions.Default));

    /// <summary>Builds an <see cref="IngestItemDto"/> targeting <c>planner</c> for a project task.</summary>
    public async Task<IngestItemDto?> BuildPlannerIngestItemAsync(string taskId, CancellationToken ct = default)
    {
        var task = await _db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return null;
        }

        var phase = await _db.Phases.AsNoTracking().FirstOrDefaultAsync(p => p.Id == task.PhaseId, ct);
        var project = phase is null
            ? null
            : await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == phase.ProjectId, ct);

        var priorityToken = task.Priority switch
        {
            TaskPriority.High => " !high",
            TaskPriority.Low => " !low",
            _ => string.Empty
        };
        var skillToken = string.IsNullOrWhiteSpace(task.SkillName) ? " +Craft" : $" +{task.SkillName.Replace(" ", "")}";
        var prefix = project is null ? string.Empty : $"[{project.Name}] ";
        var tags = JsonSerializer.Deserialize<string[]>(task.TagsJson, CitadelJsonOptions.Default) ?? [];
        if (task.ExecutionMode == ProjectExecutionMode.Async && !tags.Contains("low-hanging-fruit", StringComparer.OrdinalIgnoreCase))
        {
            tags = [.. tags, "low-hanging-fruit"];
        }
        if (!tags.Contains("synced-from:project-mgmt", StringComparer.OrdinalIgnoreCase))
        {
            tags = [.. tags, "synced-from:project-mgmt"];
        }

        return new IngestItemDto(
            $"{prefix}{task.Title}{priorityToken}{skillToken} @weekly",
            "planner",
            task.Priority,
            tags);
    }

    /// <summary>Builds <c>ProjectTaskSynced</c> events for all unblocked incomplete tasks in active phases.</summary>
    public async Task<IReadOnlyList<CitadelEventEnvelope>> BuildUnblockedTaskSyncEventsAsync(CancellationToken ct = default)
    {
        var (projects, phases, tasks) = await GetSnapshotAsync(ct);
        var taskLookup = tasks.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        var unblocked = await GetUnblockedCitadelTasksAsync(ct);

        var events = new List<CitadelEventEnvelope>(unblocked.Count);
        foreach (var dto in unblocked.Where(t => !t.IsCompleted))
        {
            taskLookup.TryGetValue(dto.Id, out var raw);
            var impact = raw?.ExecutionMode == ProjectExecutionMode.Async ? "LowImpact" : "Focused";
            var skill = string.IsNullOrWhiteSpace(raw?.SkillName) ? "Craft" : raw.SkillName;
            var tags = (dto.Tags ?? [])
                .Append("synced-from:project-mgmt")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            events.Add(new CitadelEventEnvelope(
                Guid.NewGuid(),
                "ProjectTaskSynced",
                ModuleId,
                DateTimeOffset.UtcNow,
                Guid.NewGuid().ToString("N"),
                JsonSerializer.Serialize(
                    new
                    {
                        dto.Title,
                        dto.Priority,
                        Impact = impact,
                        Skill = skill,
                        dto.DueUtc,
                        Tags = tags
                    },
                    CitadelJsonOptions.Default)));
        }

        return events;
    }

    /// <summary>
    /// Handles an incoming <see cref="CitadelEventEnvelope"/> (such as <c>TaskCompleted</c> from Planner)
    /// and marks the matching synced project task complete without re-emitting events.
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
        string? projectName = null;
        var taskTitle = rawTitle;
        if (rawTitle.StartsWith('[') && rawTitle.IndexOf("] ", StringComparison.Ordinal) is int closeIdx && closeIdx > 1)
        {
            projectName = rawTitle[1..closeIdx];
            taskTitle = rawTitle[(closeIdx + 2)..];
        }

        IQueryable<ProjectTaskEntity> query = _db.Tasks.Where(t => !t.IsCompleted && t.Title == taskTitle);
        if (!string.IsNullOrWhiteSpace(projectName))
        {
            var matchingPhaseIds = await (
                from ph in _db.Phases
                join p in _db.Projects on ph.ProjectId equals p.Id
                where p.Name == projectName
                select ph.Id).ToListAsync(ct);

            query = query.Where(t => matchingPhaseIds.Contains(t.PhaseId));
        }

        var entity = await query.FirstOrDefaultAsync(ct);
        if (entity is null)
        {
            return false;
        }

        entity.IsCompleted = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    private sealed record ExternalTaskCompletedPayload(string? Id, string? Title, string? SyncedFrom, IReadOnlyList<string>? Tags);

    private static ProjectTask ToModel(ProjectTaskEntity e) =>
        new(
            e.Id,
            e.PhaseId,
            e.Title,
            e.IsCompleted,
            e.ExecutionMode,
            e.OrderIndex,
            e.Priority,
            e.SkillName,
            JsonSerializer.Deserialize<string[]>(e.TagsJson, CitadelJsonOptions.Default) ?? []);
}
