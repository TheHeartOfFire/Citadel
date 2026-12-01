namespace Citadel.Contracts.Enums;

/// <summary>
/// Declares which standard Hub projections or features a module supports.
/// </summary>
public enum ModuleCapability
{
    /// <summary>Module exposes <c>GET /citadel/calendar</c> events for the consolidated Hub calendar.</summary>
    Calendar,

    /// <summary>Module exposes <c>GET /citadel/tasks</c> and task toggling for the compiled task list.</summary>
    Tasks,

    /// <summary>Module exposes <c>GET /citadel/metrics</c> telemetry cards.</summary>
    Metrics,

    /// <summary>Module accepts <c>POST /citadel/ingest</c> items from the Hub quick-capture bar.</summary>
    Ingest,

    /// <summary>Module publishes or subscribes to cross-module events via <c>POST /citadel/events</c>.</summary>
    Events
}
