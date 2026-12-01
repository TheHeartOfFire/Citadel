using System.Collections.Concurrent;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Services;

/// <summary>
/// Thread-safe in-memory implementation of <see cref="IModuleRegistry"/>.
/// </summary>
public sealed class ModuleRegistry : IModuleRegistry
{
    private readonly ConcurrentDictionary<string, ModuleRegistration> _modules = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new <see cref="ModuleRegistry"/>.
    /// </summary>
    /// <param name="timeProvider">Optional time provider for deterministic timestamps.</param>
    public ModuleRegistry(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public Task<ModuleRegistration> RegisterAsync(
        Uri baseAddress,
        ModuleManifest manifest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);
        ArgumentNullException.ThrowIfNull(manifest);
        cancellationToken.ThrowIfCancellationRequested();

        var now = _timeProvider.GetUtcNow();
        var registration = _modules.AddOrUpdate(
            manifest.Id,
            _ => new ModuleRegistration(
                ModuleId: manifest.Id,
                BaseAddress: baseAddress,
                Manifest: manifest,
                AiTrustTier: manifest.DefaultAiTrustTier,
                ThemeOverrideId: null,
                IsEnabled: true,
                RegisteredUtc: now,
                LastSeenUtc: now),
            (_, existing) => existing with
            {
                BaseAddress = baseAddress,
                Manifest = manifest,
                LastSeenUtc = now
            });

        return Task.FromResult(registration);
    }

    /// <inheritdoc />
    public Task<ModuleRegistration?> GetAsync(string moduleId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        cancellationToken.ThrowIfCancellationRequested();

        _modules.TryGetValue(moduleId, out var registration);
        return Task.FromResult(registration);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ModuleRegistration>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ModuleRegistration> list = _modules.Values
            .OrderBy(m => m.ModuleId, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult(list);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ModuleRegistration>> GetEnabledByCapabilityAsync(
        ModuleCapability capability,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ModuleRegistration> list = _modules.Values
            .Where(m => m.IsEnabled && m.Supports(capability))
            .OrderBy(m => m.ModuleId, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult(list);
    }

    /// <inheritdoc />
    public Task<bool> SetEnabledAsync(string moduleId, bool isEnabled, CancellationToken cancellationToken = default) =>
        UpdateAsync(moduleId, m => m with { IsEnabled = isEnabled }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> SetAiTrustTierAsync(string moduleId, AiTrustTier trustTier, CancellationToken cancellationToken = default) =>
        UpdateAsync(moduleId, m => m with { AiTrustTier = trustTier }, cancellationToken);

    /// <inheritdoc />
    public Task<bool> SetThemeOverrideAsync(string moduleId, string? themeId, CancellationToken cancellationToken = default)
    {
        var normalized = string.IsNullOrWhiteSpace(themeId) ? null : themeId.Trim();
        return UpdateAsync(moduleId, m => m with { ThemeOverrideId = normalized }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> RemoveAsync(string moduleId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_modules.TryRemove(moduleId, out _));
    }

    private Task<bool> UpdateAsync(
        string moduleId,
        Func<ModuleRegistration, ModuleRegistration> update,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_modules.TryGetValue(moduleId, out var existing))
        {
            return Task.FromResult(false);
        }

        _modules[moduleId] = update(existing);
        return Task.FromResult(true);
    }
}
