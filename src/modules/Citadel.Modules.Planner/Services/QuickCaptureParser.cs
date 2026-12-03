using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;

namespace Citadel.Modules.Planner.Services;

/// <summary>
/// Parses lightweight inline quick-capture tokens (<c>!high</c>/<c>!low</c>, <c>@today</c>/<c>@week</c>/<c>@month</c>,
/// <c>+Skill</c>, and <c>#tag</c>) from raw capture text.
/// </summary>
public static class QuickCaptureParser
{
    /// <summary>Parses <paramref name="item"/> into structured planner fields.</summary>
    public static ParsedQuickCapture Parse(IngestItemDto item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var priority = item.Priority;
        var scope = IntentionScope.None;
        string? skill = null;
        var tags = new List<string>(item.Tags ?? []);
        var titleWords = new List<string>();

        foreach (var rawToken in item.RawText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (rawToken.Equals("!high", StringComparison.OrdinalIgnoreCase))
            {
                priority = TaskPriority.High;
            }
            else if (rawToken.Equals("!low", StringComparison.OrdinalIgnoreCase))
            {
                priority = TaskPriority.Low;
            }
            else if (rawToken.Equals("@today", StringComparison.OrdinalIgnoreCase))
            {
                scope = IntentionScope.Daily;
            }
            else if (rawToken.Equals("@week", StringComparison.OrdinalIgnoreCase))
            {
                scope = IntentionScope.Weekly;
            }
            else if (rawToken.Equals("@month", StringComparison.OrdinalIgnoreCase))
            {
                scope = IntentionScope.Monthly;
            }
            else if (rawToken.StartsWith('+') && rawToken.Length > 1)
            {
                skill = rawToken[1..];
            }
            else if (rawToken.StartsWith('#') && rawToken.Length > 1)
            {
                var tag = rawToken[1..];
                if (!tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                {
                    tags.Add(tag);
                }
            }
            else
            {
                titleWords.Add(rawToken);
            }
        }

        var title = string.Join(' ', titleWords).Trim();
        return new ParsedQuickCapture(
            string.IsNullOrWhiteSpace(title) ? item.RawText.Trim() : title,
            priority,
            scope,
            skill,
            tags);
    }
}
