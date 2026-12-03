using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Citadel.Hub.App.Localization;
using Citadel.Hub.App.Theming;
using Citadel.Hub.App.ViewModels;
using Citadel.Hub.App.Views;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Services;
using Citadel.Hub.Infrastructure.Discovery;
using Citadel.Hub.Infrastructure.Http;
using Citadel.Hub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Citadel.Hub.App;

/// <summary>
/// Avalonia application class for Citadel Hub.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;

    /// <inheritdoc />
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        new ThemeEngine().ApplyTheme(BuiltInThemes.HeartfireDark.Id);
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _services = ConfigureServices();
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CitadelDbContext>();
            var dbPath = db.Database.GetDbConnection().DataSource;
            SqliteDatabaseInitializer.InitializeAsync(db, dbPath).GetAwaiter().GetResult();

            var vm = _services.GetRequiredService<CommandCenterViewModel>();
            desktop.MainWindow = new MainWindow { DataContext = vm };
            _ = vm.LoadCommand.ExecuteAsync(null);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();
        var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel");
        var dbPath = Path.Combine(appDataDir, "citadel.db");

        services.AddDbContext<CitadelDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
        services.AddSingleton<IThemeEngine>(_ => new ThemeEngine());
        services.AddSingleton<ILocalizationService, ResxLocalizationService>();
        services.AddSingleton(_ => new HttpClient());
        services.AddSingleton<IModuleClient>(sp =>
        {
            var loc = sp.GetRequiredService<ILocalizationService>();
            var theme = sp.GetRequiredService<IThemeEngine>();
            return new HttpModuleClient(
                sp.GetRequiredService<HttpClient>(),
                () => loc.CurrentCulture.Name,
                () => theme.CurrentTheme.Id);
        });
        services.AddScoped<IModuleRegistry, SqliteModuleRegistry>();
        services.AddScoped<INorthStarStore, SqliteNorthStarStore>();
        services.AddScoped<IHubAggregator, HubAggregator>();
        services.AddScoped<IIngestRouter, IngestRouter>();
        services.AddScoped<LocalModuleDiscoveryService>(sp =>
            new LocalModuleDiscoveryService(
                sp.GetRequiredService<IModuleRegistry>(),
                sp.GetRequiredService<HttpClient>()));
        services.AddTransient<CommandCenterViewModel>();

        return services.BuildServiceProvider();
    }
}
