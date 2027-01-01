using Citadel.Modules.Journaling.Domain;

namespace Citadel.Modules.Journaling.Data;

/// <summary>
/// EF Core entity for a private journal entry in <c>journaling.db</c>.
/// </summary>
public sealed class JournalEntryEntity
{
    /// <summary>Unique entry identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Entry title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Private entry body text.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Recorded mood.</summary>
    public JournalMood Mood { get; set; } = JournalMood.Calm;

    /// <summary>JSON-serialized tags list.</summary>
    public string TagsJson { get; set; } = "[]";

    /// <summary>Optional reflection prompt that inspired the entry.</summary>
    public string? PromptUsed { get; set; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>UTC last update timestamp.</summary>
    public DateTimeOffset UpdatedUtc { get; set; }
}
