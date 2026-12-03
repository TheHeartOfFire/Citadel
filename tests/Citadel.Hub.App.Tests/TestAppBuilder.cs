using Avalonia;
using Avalonia.Headless;
using Citadel.Hub.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Citadel.Hub.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        Program.BuildAvaloniaApp()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
