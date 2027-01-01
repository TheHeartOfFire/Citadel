using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;

namespace Citadel.Modules.ProjectMgmt.Domain;

/// <summary>Parsed quick-capture fields for a new <see cref="ProjectTask"/>.</summary>
public sealed record ParsedProjectCapture(
    string Title,
    TaskPriority Priority,
    ProjectExecutionMode ExecutionMode,
    string? SkillName,
    IReadOnlyList<string> Tags);

/// <summary>
/// Parses <c>!high</c>/<c>!low</c>, <c>~async</c>, <c>+Skill</c>, and <c>#tag</c> tokens from quick-capture text.
/// </summary>
public static class ProjectQuickCaptureParser
{
    /// <summary>Parses <paramref name="item"/> into structured project task fields.</summary>
    public static ParsedProjectCapture Parse(IngestItemDto item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var priority = item.Priority;
        var mode = ProjectExecutionMode.Sequential;
        string? skill = null;
        var tags = new List<string>(item.Tags ?? []);
        var words = new List<string>();

        foreach (var token in item.RawText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Equals("!high", StringComparison.OrdinalIgnoreCase))
            {
                priority = TaskPriority.High;
            }
            else if (token.Equals("!low", StringComparison.OrdinalIgnoreCase))
            {
                priority = TaskPriority.Low;
            }
            else if (token.Equals("~async", StringComparison.OrdinalIgnoreCase))
            {
                mode = ProjectExecutionMode.Async;
            }
            else if (token.StartsWith('+') && token.Length > 1)
            {
                skill = token[1..];
            }
            else if (token.StartsWith('#') && token.Length > 1)
            {
                var tag = token[1..];
                if (!tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                {
                    tags.Add(tag);
                }
            }
            else
            {
                words.Add(token);
            }
        }

        var title = string.Join(' ', words).Trim();
        return new ParsedProjectCapture(
            string.IsNullOrWhiteSpace(title) ? item.RawText.Trim() : title,
            priority,
            mode,
            skill,
            tags);
    }
}
