namespace Citadel.Modules.Planner.Domain;

/// <summary>
/// Represents a scheduled block on the user's timeline (elastic work block, focused chore, or leisure),
/// optionally recurring on a <see cref="RecurrencePattern"/>.
/// </summary>
public sealed record TimeBlock(
    string Id,
    string Title,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    BandwidthMode Bandwidth = BandwidthMode.Focused,
    string? LinkedTaskId = null,
    RecurrencePattern Recurrence = RecurrencePattern.None)
{
    /// <summary>
    /// Expands this block into all concrete occurrences overlapping [<paramref name="fromUtc"/>, <paramref name="toUtc"/>].
    /// </summary>
    public IReadOnlyList<TimeBlock> ExpandOccurrences(DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        if (Recurrence == RecurrencePattern.None)
        {
            return EndUtc >= fromUtc && StartUtc <= toUtc ? [this] : [];
        }

        var duration = EndUtc - StartUtc;
        var results = new List<TimeBlock>();
        var firstDate = DateOnly.FromDateTime((fromUtc > StartUtc ? fromUtc : StartUtc).UtcDateTime);
        var lastDate = DateOnly.FromDateTime(toUtc.UtcDateTime);
        var timeOfDay = TimeOnly.FromTimeSpan(StartUtc.TimeOfDay);

        for (var d = firstDate; d <= lastDate; d = d.AddDays(1))
        {
            if (!MatchesDate(d))
            {
                continue;
            }

            var occStart = new DateTimeOffset(d.ToDateTime(timeOfDay), TimeSpan.Zero);
            var occEnd = occStart + duration;
            if (occStart >= StartUtc && occEnd >= fromUtc && occStart <= toUtc)
            {
                results.Add(this with { StartUtc = occStart, EndUtc = occEnd });
            }
        }

        return results;
    }

    private bool MatchesDate(DateOnly date) =>
        Recurrence switch
        {
            RecurrencePattern.Daily => true,
            RecurrencePattern.Weekdays => date.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday,
            RecurrencePattern.Weekends => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
            RecurrencePattern.Weekly => date.DayOfWeek == StartUtc.DayOfWeek,
            RecurrencePattern.Monthly => date.Day == StartUtc.Day,
            _ => false
        };
}
