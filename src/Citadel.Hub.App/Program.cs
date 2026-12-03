using Avalonia;

namespace Citadel.Hub.App;

/// <summary>
/// Application entry point for the Citadel Hub Avalonia desktop shell.
/// </summary>
public static class Program
{
    /// <summary>
    /// Launches the Avalonia desktop application.
    /// </summary>
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>
    /// Configures the Avalonia <see cref="AppBuilder"/> (also used by headless UI tests).
    /// </summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
