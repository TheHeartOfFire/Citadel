using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Hub.Infrastructure.Persistence;

/// <summary>
/// SQLite-backed implementation of <see cref="IModuleRegistry"/> that persists module registrations
/// and user preferences across Hub restarts.
/// </summary>
public sealed class SqliteModuleRegistry : IModuleRegistry
{
    private readonly CitadelDbContext _db;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new <see cref="SqliteModuleRegistry"/>.
    /// </summary>
    public SqliteModuleRegistry(CitadelDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<ModuleRegistration> RegisterAsync(
        Uri baseAddress,
        ModuleManifest manifest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);
        ArgumentNullException.ThrowIfNull(manifest);

        var now = _timeProvider.GetUtcNow();
        var entity = await _db.Modules
            .FirstOrDefaultAsync(m => m.ModuleId == manifest.Id, cancellationToken);

        if (entity is null)
        {
            entity = new ModuleRegistrationEntity
            {
                ModuleId = manifest.Id,
                BaseAddress = baseAddress.ToString(),
                ManifestJson = JsonSerializer.Serialize(manifest, CitadelJsonOptions.Default),
                AiTrustTier = manifest.DefaultAiTrustTier,
                IsEnabled = true,
                RegisteredUtc = now,
                LastSeenUtc = now
            };
            _db.Modules.Add(entity);
        }
        else
        {
            entity.BaseAddress = baseAddress.ToString();
            entity.ManifestJson = JsonSerializer.Serialize(manifest, CitadelJsonOptions.Default);
            entity.LastSeenUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<ModuleRegistration?> GetAsync(string moduleId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);

        var entity = await _db.Modules
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ModuleId == moduleId, cancellationToken);

        return entity is null ? null : ToModel(entity);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ModuleRegistration>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _db.Modules
            .AsNoTracking()
            .OrderBy(m => m.ModuleId)
            .ToListAsync(cancellationToken);

        return entities.Select(ToModel).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ModuleRegistration>> GetEnabledByCapabilityAsync(
        ModuleCapability capability,
        CancellationToken cancellationToken = default)
    {
        var entities = await _db.Modules
            .AsNoTracking()
            .Where(m => m.IsEnabled)
            .OrderBy(m => m.ModuleId)
            .ToListAsync(cancellationToken);

        return entities
            .Select(ToModel)
            .Where(m => m.Supports(capability))
            .ToArray();
    }

    /// <inheritdoc />
    public Task<bool> SetEnabledAsync(string moduleId, bool isEnabled, CancellationToken cancellationToken = default) =>
        UpdateEntityAsync(moduleId, e => e.IsEnabled = isEnabled, cancellationToken);

    /// <inheritdoc />
    public Task<bool> SetAiTrustTierAsync(string moduleId, AiTrustTier trustTier, CancellationToken cancellationToken = default) =>
        UpdateEntityAsync(moduleId, e => e.AiTrustTier = trustTier, cancellationToken);

    /// <inheritdoc />
    public Task<bool> SetThemeOverrideAsync(string moduleId, string? themeId, CancellationToken cancellationToken = default)
    {
        var normalized = string.IsNullOrWhiteSpace(themeId) ? null : themeId.Trim();
        return UpdateEntityAsync(moduleId, e => e.ThemeOverrideId = normalized, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(string moduleId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);

        var entity = await _db.Modules.FirstOrDefaultAsync(m => m.ModuleId == moduleId, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        _db.Modules.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<bool> UpdateEntityAsync(
        string moduleId,
        Action<ModuleRegistrationEntity> update,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);

        var entity = await _db.Modules.FirstOrDefaultAsync(m => m.ModuleId == moduleId, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        update(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static ModuleRegistration ToModel(ModuleRegistrationEntity entity)
    {
        var manifest = JsonSerializer.Deserialize<ModuleManifest>(entity.ManifestJson, CitadelJsonOptions.Default)
            ?? throw new InvalidOperationException($"Corrupt manifest JSON stored for module '{entity.ModuleId}'.");

        return new ModuleRegistration(
            ModuleId: entity.ModuleId,
            BaseAddress: new Uri(entity.BaseAddress),
            Manifest: manifest,
            AiTrustTier: entity.AiTrustTier,
            ThemeOverrideId: entity.ThemeOverrideId,
            IsEnabled: entity.IsEnabled,
            RegisteredUtc: entity.RegisteredUtc,
            LastSeenUtc: entity.LastSeenUtc);
    }
}
