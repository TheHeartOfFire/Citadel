using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Citadel.Modules.Sdk;

/// <summary>
/// Extension methods that turn any ASP.NET Core Minimal API into a Citadel spoke module
/// with standard JSON serialization, <c>/citadel/manifest</c>, <c>/citadel/health</c>,
/// and automatic local discovery heartbeats.
/// </summary>
public static class CitadelModuleExtensions
{
    /// <summary>
    /// Configures ASP.NET Core HTTP JSON options with <see cref="CitadelJsonOptions.ApplyTo"/>.
    /// </summary>
    public static IServiceCollection AddCitadelModuleDefaults(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.ConfigureHttpJsonOptions(options =>
            CitadelJsonOptions.ApplyTo(options.SerializerOptions));

        services.AddHttpClient();
        services.AddSingleton<ISpokeDispatcher, DiscoverySpokeDispatcher>();

        return services;
    }

    /// <summary>
    /// Maps <c>GET /citadel/manifest</c> and <c>GET /citadel/health</c>, and manages the module's
    /// local discovery heartbeat file (<c>%AppData%/Citadel/discovery/{id}.json</c>) across startup and shutdown.
    /// </summary>
    /// <param name="app">The module's <see cref="WebApplication"/>.</param>
    /// <param name="manifest">Manifest describing the module. If <see cref="ModuleManifest.LaunchUrl"/> is blank, it is populated from the incoming request host.</param>
    /// <param name="healthStatusProvider">Optional health status callback (defaults to <c>Healthy</c>).</param>
    /// <param name="discoveryDirectory">Optional discovery directory override.</param>
    public static WebApplication UseCitadelSpoke(
        this WebApplication app,
        ModuleManifest manifest,
        Func<(string Status, string? Detail)>? healthStatusProvider = null,
        string? discoveryDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(manifest);

        app.MapGet("/citadel/manifest", (HttpContext ctx) =>
        {
            var resolvedLaunchUrl = string.IsNullOrWhiteSpace(manifest.LaunchUrl)
                ? $"{ctx.Request.Scheme}://{ctx.Request.Host}"
                : manifest.LaunchUrl;

            return Results.Ok(manifest with { LaunchUrl = resolvedLaunchUrl });
        });

        app.MapGet("/citadel/health", () =>
        {
            var (status, detail) = healthStatusProvider?.Invoke() ?? ("Healthy", (string?)null);
            return Results.Ok(new ModuleHealthDto(manifest.Id, status, DateTimeOffset.UtcNow, detail));
        });

        var dir = string.IsNullOrWhiteSpace(discoveryDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel", "discovery")
            : discoveryDirectory;
        var heartbeatPath = Path.Combine(dir, $"{manifest.Id}.json");

        void WriteHeartbeat()
        {
            var baseUrl = app.Urls.FirstOrDefault()
                ?? (string.IsNullOrWhiteSpace(manifest.LaunchUrl) ? "http://localhost:5000" : manifest.LaunchUrl);

            Directory.CreateDirectory(dir);
            var heartbeat = new
            {
                ModuleId = manifest.Id,
                ProcessId = Environment.ProcessId,
                ManifestUrl = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "citadel/manifest"),
                UpdatedUtc = DateTimeOffset.UtcNow
            };
            File.WriteAllText(heartbeatPath, JsonSerializer.Serialize(heartbeat, CitadelJsonOptions.Default));
        }

        Timer? refreshTimer = null;

        app.Lifetime.ApplicationStarted.Register(() =>
        {
            WriteHeartbeat();
            refreshTimer = new Timer(_ =>
            {
                try
                {
                    if (!File.Exists(heartbeatPath))
                    {
                        WriteHeartbeat();
                    }
                }
                catch
                {
                    // Ignore transient file I/O errors during shutdown.
                }
            }, null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
        });

        app.Lifetime.ApplicationStopping.Register(() =>
        {
            refreshTimer?.Dispose();
            if (!File.Exists(heartbeatPath))
            {
                return;
            }

            try
            {
                var doc = JsonDocument.Parse(File.ReadAllText(heartbeatPath));
                if (doc.RootElement.TryGetProperty("processId", out var pidProp)
                    && pidProp.TryGetInt32(out var ownerPid)
                    && ownerPid != Environment.ProcessId)
                {
                    return;
                }
            }
            catch
            {
                // If unreadable, fall through and clean up.
            }

            File.Delete(heartbeatPath);
        });

        return app;
    }
}
