namespace Citadel.Modules.Journaling.Domain;

/// <summary>
/// Mood classification attached to a journal entry for private trend tracking.
/// </summary>
public enum JournalMood
{
    /// <summary>Neutral or uncategorized reflection.</summary>
    Calm = 0,
    /// <summary>Deep focus or productive flow.</summary>
    Focused = 1,
    /// <summary>High energy or motivated.</summary>
    Energized = 2,
    /// <summary>Appreciative or grounded.</summary>
    Grateful = 3,
    /// <summary>Low energy or fatigued.</summary>
    Tired = 4,
    /// <summary>Overwhelmed or tense.</summary>
    Stressed = 5
}
