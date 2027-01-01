namespace Citadel.Modules.Journaling.Domain;

/// <summary>
/// Represents a local-first private journal entry.
/// </summary>
public sealed record JournalEntry(
    string Id,
    string Title,
    string Content,
    JournalMood Mood,
    IReadOnlyList<string> Tags,
    string? PromptUsed,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc,
    int WordCount);
