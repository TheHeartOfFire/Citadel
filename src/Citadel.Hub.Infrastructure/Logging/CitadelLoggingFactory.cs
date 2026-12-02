using Serilog;
using Serilog.Core;

namespace Citadel.Hub.Infrastructure.Logging;

/// <summary>
/// Configures structured Serilog loggers with privacy-first redaction and rolling local log files.
/// </summary>
public static class CitadelLoggingFactory
{
    /// <summary>
    /// Returns the default log directory (<c>%AppData%/Citadel/logs</c>).
    /// </summary>
    public static string GetDefaultLogDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Citadel",
            "logs");

    /// <summary>
    /// Creates a rolling daily Serilog <see cref="Logger"/> with <see cref="CitadelSensitiveDataDestructuringPolicy"/> enabled.
    /// </summary>
    /// <param name="logDirectory">Optional directory override (defaults to <c>%AppData%/Citadel/logs</c>).</param>
    /// <returns>Configured disposable Serilog <see cref="Logger"/>.</returns>
    public static Logger CreateFileLogger(string? logDirectory = null)
    {
        var dir = string.IsNullOrWhiteSpace(logDirectory) ? GetDefaultLogDirectory() : logDirectory;
        Directory.CreateDirectory(dir);

        var logPath = Path.Combine(dir, "citadel-.log");
        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .Destructure.With<CitadelSensitiveDataDestructuringPolicy>()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
            .CreateLogger();
    }
}
