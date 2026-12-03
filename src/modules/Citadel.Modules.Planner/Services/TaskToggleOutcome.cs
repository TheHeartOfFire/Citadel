using Citadel.Contracts.Models;
using Citadel.Modules.Planner.Domain;

namespace Citadel.Modules.Planner.Services;

/// <summary>
/// Result of toggling a <see cref="PlannerTask"/>, including any RPG XP awarded and emitted domain events.
/// </summary>
public sealed record TaskToggleOutcome(
    PlannerTask Task,
    int XpAwarded,
    IReadOnlyList<CitadelEventEnvelope> EmittedEvents);
