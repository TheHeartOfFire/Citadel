using Citadel.Contracts.Enums;

namespace Citadel.Contracts.Models;

/// <summary>
/// Represents a single KPI or telemetry card rendered on the Hub's unified overview strip.
/// </summary>
/// <param name="Id">Module-scoped unique metric identifier.</param>
/// <param name="ModuleId">Identifier of the source module.</param>
/// <param name="Label">Localized metric title (e.g., <c>Monthly Remaining</c> or <c>HRV</c>).</param>
/// <param name="Value">Formatted metric value (e.g., <c>$1,240</c> or <c>68</c>).</param>
/// <param name="Unit">Optional unit suffix (e.g., <c>ms</c>, <c>hrs</c>).</param>
/// <param name="Delta">Optional trend indicator text (e.g., <c>+5%</c>).</param>
/// <param name="Category">Metric domain category for grouping and non-color icon selection.</param>
/// <param name="IsPositiveTrend">Optional indicator of whether the delta represents a favorable direction.</param>
public sealed record MetricCardDto(
    string Id,
    string ModuleId,
    string Label,
    string Value,
    string? Unit = null,
    string? Delta = null,
    MetricCategory Category = MetricCategory.Custom,
    bool? IsPositiveTrend = null);
