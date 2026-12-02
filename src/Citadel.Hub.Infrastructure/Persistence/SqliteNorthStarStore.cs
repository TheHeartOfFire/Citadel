using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Citadel.Hub.Infrastructure.Persistence;

/// <summary>
/// SQLite-backed implementation of <see cref="INorthStarStore"/>.
/// </summary>
public sealed class SqliteNorthStarStore : INorthStarStore
{
    private readonly CitadelDbContext _db;

    /// <summary>
    /// Initializes a new <see cref="SqliteNorthStarStore"/>.
    /// </summary>
    public SqliteNorthStarStore(CitadelDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    /// <inheritdoc />
    public async Task<NorthStarProfile> GetAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _db.NorthStarProfiles
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var entity = entities
            .OrderByDescending(e => e.UpdatedUtc)
            .FirstOrDefault();

        return entity is null ? NorthStarProfile.CreateDefault() : ToModel(entity);
    }

    /// <inheritdoc />
    public async Task SaveAsync(NorthStarProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var entity = await _db.NorthStarProfiles
            .FirstOrDefaultAsync(e => e.Id == profile.Id, cancellationToken);

        if (entity is null)
        {
            entity = new NorthStarProfileEntity { Id = profile.Id };
            _db.NorthStarProfiles.Add(entity);
        }

        entity.DisplayName = profile.DisplayName;
        entity.MissionStatement = profile.MissionStatement;
        entity.CoreValuesJson = JsonSerializer.Serialize(profile.CoreValues, CitadelJsonOptions.Default);
        entity.LongTermGoalsJson = JsonSerializer.Serialize(profile.LongTermGoals, CitadelJsonOptions.Default);
        entity.WeeklyIntentionsJson = JsonSerializer.Serialize(profile.WeeklyIntentions, CitadelJsonOptions.Default);
        entity.DailyFocus = profile.DailyFocus;
        entity.UpdatedUtc = profile.UpdatedUtc;

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static NorthStarProfile ToModel(NorthStarProfileEntity entity) =>
        new(
            Id: entity.Id,
            DisplayName: entity.DisplayName,
            MissionStatement: entity.MissionStatement,
            CoreValues: DeserializeList(entity.CoreValuesJson),
            LongTermGoals: DeserializeList(entity.LongTermGoalsJson),
            WeeklyIntentions: DeserializeList(entity.WeeklyIntentionsJson),
            DailyFocus: entity.DailyFocus,
            UpdatedUtc: entity.UpdatedUtc);

    private static IReadOnlyList<string> DeserializeList(string json) =>
        JsonSerializer.Deserialize<string[]>(json, CitadelJsonOptions.Default) ?? [];
}
