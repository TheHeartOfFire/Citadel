using System.Text.Json;
using System.Text.RegularExpressions;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Modules.Journaling.Data;
using Citadel.Modules.Journaling.Domain;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Journaling.Services;

/// <summary>
/// Manages private local-first journal entries, daily reflection prompts, mood trends, and privacy-safe Hub metrics.
/// </summary>
public sealed partial class JournalingService
{
    /// <summary>Canonical Citadel module identifier.</summary>
    public const string ModuleId = "journaling";

    private readonly JournalingDbContext _db;

    /// <summary>Initializes a new <see cref="JournalingService"/>.</summary>
    public JournalingService(JournalingDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    /// <summary>Creates and persists a new private <see cref="JournalEntry"/>.</summary>
    public async Task<JournalEntry> CreateEntryAsync(
        string? title,
        string content,
        JournalMood mood = JournalMood.Calm,
        IReadOnlyList<string>? tags = null,
        string? promptUsed = null,
        DateTimeOffset? createdUtc = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        var now = createdUtc ?? DateTimeOffset.UtcNow;
        var cleanContent = content.Trim();
        var resolvedTitle = string.IsNullOrWhiteSpace(title)
            ? BuildDefaultTitle(cleanContent, now)
            : title.Trim();

        var entity = new JournalEntryEntity
        {
            Id = $"jrn-{Guid.NewGuid():N}"[..12],
            Title = resolvedTitle,
            Content = cleanContent,
            Mood = mood,
            TagsJson = JsonSerializer.Serialize(NormalizeTags(tags), CitadelJsonOptions.Default),
            PromptUsed = string.IsNullOrWhiteSpace(promptUsed) ? null : promptUsed.Trim(),
            CreatedUtc = now,
            UpdatedUtc = now
        };

        _db.Entries.Add(entity);
        await _db.SaveChangesAsync(ct);
        return ToModel(entity);
    }

    /// <summary>Updates an existing journal entry's title, content, mood, and tags.</summary>
    public async Task<JournalEntry?> UpdateEntryAsync(
        string id,
        string? title,
        string content,
        JournalMood mood,
        IReadOnlyList<string>? tags = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        var entity = await _db.Entries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entity is null)
        {
            return null;
        }

        var cleanContent = content.Trim();
        entity.Title = string.IsNullOrWhiteSpace(title) ? BuildDefaultTitle(cleanContent, entity.CreatedUtc) : title.Trim();
        entity.Content = cleanContent;
        entity.Mood = mood;
        entity.TagsJson = JsonSerializer.Serialize(NormalizeTags(tags), CitadelJsonOptions.Default);
        entity.UpdatedUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return ToModel(entity);
    }

    /// <summary>Deletes a journal entry by ID.</summary>
    public async Task<bool> DeleteEntryAsync(string id, CancellationToken ct = default)
    {
        var entity = await _db.Entries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entity is null)
        {
            return false;
        }

        _db.Entries.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Returns journal entries ordered newest-first, optionally filtered by mood or search query.</summary>
    public async Task<IReadOnlyList<JournalEntry>> GetEntriesAsync(
        JournalMood? mood = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var rows = await _db.Entries.AsNoTracking().ToListAsync(ct);
        IEnumerable<JournalEntry> entries = rows
            .Select(ToModel)
            .OrderByDescending(e => e.CreatedUtc);

        if (mood.HasValue)
        {
            entries = entries.Where(e => e.Mood == mood.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            entries = entries.Where(e =>
                e.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || e.Content.Contains(term, StringComparison.OrdinalIgnoreCase)
                || e.Tags.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        return entries.ToArray();
    }

    /// <summary>Parses a quick-capture <see cref="IngestItemDto"/> into a private journal entry.</summary>
    public async Task<JournalEntry> IngestAsync(IngestItemDto item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        var text = item.RawText ?? string.Empty;
        var mood = JournalMood.Calm;
        var tags = new List<string>(item.Tags ?? []);

        var moodMatch = MoodTokenRegex().Match(text);
        if (moodMatch.Success && Enum.TryParse<JournalMood>(moodMatch.Groups[1].Value, ignoreCase: true, out var parsedMood))
        {
            mood = parsedMood;
            text = text.Replace(moodMatch.Value, " ").Trim();
        }

        foreach (Match m in TagTokenRegex().Matches(text))
        {
            tags.Add(m.Groups[1].Value);
        }

        var cleanBody = TagTokenRegex().Replace(text, " ");
        cleanBody = MultiSpaceRegex().Replace(cleanBody, " ").Trim();
        if (string.IsNullOrWhiteSpace(cleanBody))
        {
            cleanBody = (item.RawText ?? string.Empty).Trim();
        }

        return await CreateEntryAsync(null, cleanBody, mood, tags, ct: ct);
    }

    /// <summary>Builds privacy-safe <see cref="MetricCardDto"/> telemetry cards (never exposing entry text).</summary>
    public async Task<IReadOnlyList<MetricCardDto>> GetMetricCardsAsync(DateTimeOffset? nowUtc = null, CancellationToken ct = default)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var weekStart = now.AddDays(-7);

        var entries = await _db.Entries.AsNoTracking().ToListAsync(ct);
        var streak = ReflectionPrompts.CalculateCurrentStreak(entries.Select(e => e.CreatedUtc), today);
        var thisWeek = entries.Count(e => e.CreatedUtc >= weekStart);
        var topMood = entries.Count == 0
            ? "—"
            : entries.GroupBy(e => e.Mood).OrderByDescending(g => g.Count()).First().Key.ToString();

        return
        [
            new MetricCardDto("jrn-entries", ModuleId, "Journal Entries", entries.Count.ToString(), Category: MetricCategory.Custom),
            new MetricCardDto("jrn-streak", ModuleId, "Journaling Streak", streak.ToString(), "days", Category: MetricCategory.Productivity),
            new MetricCardDto("jrn-week", ModuleId, "Entries This Week", thisWeek.ToString(), Category: MetricCategory.Custom),
            new MetricCardDto("jrn-mood", ModuleId, "Top Mood", topMood, Category: MetricCategory.Custom)
        ];
    }

    /// <summary>Builds a privacy-safe <see cref="CitadelEventEnvelope"/> when a journal entry is logged.</summary>
    public static CitadelEventEnvelope BuildEntryCreatedEvent(JournalEntry entry, string? correlationId = null) =>
        new(
            Guid.NewGuid(),
            "JournalEntryCreated",
            ModuleId,
            entry.CreatedUtc,
            string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId,
            JsonSerializer.Serialize(new { entry.Id, Mood = entry.Mood.ToString(), entry.WordCount, entry.Tags }, CitadelJsonOptions.Default));

    private static JournalEntry ToModel(JournalEntryEntity e)
    {
        var tags = JsonSerializer.Deserialize<string[]>(e.TagsJson, CitadelJsonOptions.Default) ?? [];
        var wordCount = string.IsNullOrWhiteSpace(e.Content)
            ? 0
            : e.Content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

        return new JournalEntry(e.Id, e.Title, e.Content, e.Mood, tags, e.PromptUsed, e.CreatedUtc, e.UpdatedUtc, wordCount);
    }

    private static string BuildDefaultTitle(string content, DateTimeOffset createdUtc)
    {
        var firstLine = content.Split('\n')[0].Trim();
        if (firstLine.Length <= 48)
        {
            return firstLine;
        }

        return firstLine[..45].TrimEnd() + "...";
    }

    private static string[] NormalizeTags(IReadOnlyList<string>? tags) =>
        (tags ?? [])
            .Select(t => t.Trim().TrimStart('#'))
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    [GeneratedRegex(@"(?:!mood:|@mood:)([A-Za-z]+)", RegexOptions.IgnoreCase)]
    private static partial Regex MoodTokenRegex();

    [GeneratedRegex(@"#([A-Za-z0-9_-]+)")]
    private static partial Regex TagTokenRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceRegex();
}
