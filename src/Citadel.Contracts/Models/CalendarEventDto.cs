namespace Citadel.Contracts.Models;

/// <summary>
/// Represents a scheduled block or milestone projected onto the consolidated Hub calendar.
/// </summary>
/// <param name="Id">Module-scoped unique identifier for the calendar event.</param>
/// <param name="ModuleId">Identifier of the source module.</param>
/// <param name="Title">Display title of the event.</param>
/// <param name="StartUtc">Event start timestamp in UTC.</param>
/// <param name="EndUtc">Event end timestamp in UTC.</param>
/// <param name="Category">Optional category label (e.g., <c>Deep Work</c>, <c>Bill Due</c>).</param>
/// <param name="ColorToken">Semantic theme color token name (e.g., <c>AccentPrimary</c>).</param>
/// <param name="DeepLinkUrl">Optional URL to open this specific event inside the source module.</param>
public sealed record CalendarEventDto(
    string Id,
    string ModuleId,
    string Title,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    string? Category = null,
    string? ColorToken = null,
    string? DeepLinkUrl = null);
