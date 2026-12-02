using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Services;

/// <summary>
/// Fans out projection queries in parallel to enabled Citadel modules and merges results
/// with graceful degradation when individual modules are unreachable or fail.
/// </summary>
public sealed class HubAggregator : IHubAggregator
{
    private readonly IModuleRegistry _registry;
    private readonly IModuleClient _client;

    /// <summary>
    /// Initializes a new <see cref="HubAggregator"/>.
    /// </summary>
    /// <param name="registry">Registry of known Citadel modules.</param>
    /// <param name="client">Transport client used to query modules.</param>
    public HubAggregator(IModuleRegistry registry, IModuleClient client)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <inheritdoc />
    public async Task<AggregatedResult<CalendarEventDto>> GetCalendarEventsAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await AggregateAsync(
            ModuleCapability.Calendar,
            correlationId,
            (module, cid, ct) => _client.GetCalendarEventsAsync(module, fromUtc, toUtc, cid, ct),
            cancellationToken);

        var sorted = result.Items
            .OrderBy(e => e.StartUtc)
            .ThenBy(e => e.EndUtc)
            .ToArray();

        return result with { Items = sorted };
    }

    /// <inheritdoc />
    public async Task<AggregatedResult<CompiledTaskDto>> GetTasksAsync(
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await AggregateAsync(
            ModuleCapability.Tasks,
            correlationId,
            (module, cid, ct) => _client.GetTasksAsync(module, cid, ct),
            cancellationToken);

        var sorted = result.Items
            .OrderBy(t => t.IsCompleted)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.DueUtc ?? DateTimeOffset.MaxValue)
            .ToArray();

        return result with { Items = sorted };
    }

    /// <inheritdoc />
    public async Task<AggregatedResult<MetricCardDto>> GetMetricsAsync(
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await AggregateAsync(
            ModuleCapability.Metrics,
            correlationId,
            (module, cid, ct) => _client.GetMetricsAsync(module, cid, ct),
            cancellationToken);

        var sorted = result.Items
            .OrderBy(m => m.ModuleId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Label, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return result with { Items = sorted };
    }

    /// <inheritdoc />
    public async Task<CompiledTaskDto?> ToggleTaskAsync(
        string moduleId,
        string taskId,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);

        var module = await _registry.GetAsync(moduleId, cancellationToken);
        if (module is null || !module.IsEnabled || !module.Supports(ModuleCapability.Tasks))
        {
            return null;
        }

        var cid = NormalizeCorrelationId(correlationId);
        return await _client.ToggleTaskAsync(module, taskId, cid, cancellationToken);
    }

    private async Task<AggregatedResult<T>> AggregateAsync<T>(
        ModuleCapability capability,
        string? correlationId,
        Func<ModuleRegistration, string, CancellationToken, Task<IReadOnlyList<T>>> fetch,
        CancellationToken cancellationToken)
    {
        var cid = NormalizeCorrelationId(correlationId);
        var modules = await _registry.GetEnabledByCapabilityAsync(capability, cancellationToken);
        if (modules.Count == 0)
        {
            return new AggregatedResult<T>([], [], cid);
        }

        var tasks = modules.Select(async module =>
        {
            try
            {
                var items = await fetch(module, cid, cancellationToken);
                return (Items: items, Failure: (ModuleFailure?)null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (Items: Array.Empty<T>(), Failure: new ModuleFailure(module.ModuleId, ex.Message));
            }
        });

        var outcomes = await Task.WhenAll(tasks);

        var combinedItems = outcomes.SelectMany(o => o.Items).ToArray();
        var failures = outcomes
            .Where(o => o.Failure is not null)
            .Select(o => o.Failure!)
            .ToArray();

        return new AggregatedResult<T>(combinedItems, failures, cid);
    }

    private static string NormalizeCorrelationId(string? correlationId) =>
        string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("N") : correlationId.Trim();
}
