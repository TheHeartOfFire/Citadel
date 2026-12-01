namespace Citadel.Contracts.Conventions;

/// <summary>
/// Standard HTTP header names exchanged between Citadel Hub and connected modules.
/// </summary>
public static class CitadelHeaders
{
    /// <summary>
    /// Distributed correlation identifier used to trace a single user action across Hub and module logs.
    /// </summary>
    public const string CorrelationId = "X-Citadel-Correlation-Id";

    /// <summary>
    /// Resolved theme identifier propagated from the Hub to modules (either suite-wide or per-module override).
    /// </summary>
    public const string ThemeId = "X-Citadel-Theme";

    /// <summary>
    /// Standard IETF BCP 47 language tag indicating the active user locale.
    /// </summary>
    public const string AcceptLanguage = "Accept-Language";
}
