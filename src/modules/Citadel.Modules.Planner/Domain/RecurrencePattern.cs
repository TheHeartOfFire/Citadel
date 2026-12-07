namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Recurrence cadence for scheduled <see cref="TimeBlock"/>s and recurring tasks.
/// </summary>
public enum RecurrencePattern
{
    /// <summary>Single one-time occurrence.</summary>
    None,

    /// <summary>Repeats every day.</summary>
    Daily,

    /// <summary>Repeats Monday through Friday (skipping weekends).</summary>
    Weekdays,

    /// <summary>Repeats Saturday and Sunday.</summary>
    Weekends,

    /// <summary>Repeats once per week on the same day of week.</summary>
    Weekly,

    /// <summary>Repeats once per month on the same day of month.</summary>
    Monthly
}
