using Citadel.Contracts.Enums;

namespace Citadel.Modules.Planner.Services;

/// <summary>
/// Parsed fields extracted from an <see cref="Citadel.Contracts.Models.IngestItemDto"/>.
/// </summary>
public sealed record ParsedQuickCapture(
    string Title,
    TaskPriority Priority,
    IntentionScope Scope,
    string? SkillName,
    IReadOnlyList<string> Tags);
