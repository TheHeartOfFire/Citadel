using Citadel.Contracts.Enums;

namespace Citadel.Contracts.Models;

/// <summary>
/// Payload sent from the Hub's shared quick-capture creator to a target module's <c>POST /citadel/ingest</c> endpoint.
/// </summary>
/// <param name="RawText">Unstructured or tagged capture text entered by the user.</param>
/// <param name="TargetModuleId">Identifier of the module selected to receive this item.</param>
/// <param name="Priority">Parsed or user-selected priority level.</param>
/// <param name="Tags">Optional tags extracted from the quick-capture input.</param>
public sealed record IngestItemDto(
    string RawText,
    string TargetModuleId,
    TaskPriority Priority = TaskPriority.Normal,
    IReadOnlyList<string>? Tags = null);
