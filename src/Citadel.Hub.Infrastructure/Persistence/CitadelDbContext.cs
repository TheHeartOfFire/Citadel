using Microsoft.EntityFrameworkCore;

namespace Citadel.Hub.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for Citadel Hub state (<c>citadel.db</c>).
/// </summary>
public sealed class CitadelDbContext : DbContext
{
    /// <summary>
    /// Initializes a new <see cref="CitadelDbContext"/> with the specified options.
    /// </summary>
    public CitadelDbContext(DbContextOptions<CitadelDbContext> options)
        : base(options)
    {
    }

    /// <summary>Saved personal North Star profiles.</summary>
    public DbSet<NorthStarProfileEntity> NorthStarProfiles => Set<NorthStarProfileEntity>();

    /// <summary>Registered Citadel modules and user preferences.</summary>
    public DbSet<ModuleRegistrationEntity> Modules => Set<ModuleRegistrationEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NorthStarProfileEntity>(entity =>
        {
            entity.ToTable("NorthStarProfiles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DisplayName).IsRequired().HasMaxLength(200);
        });

        modelBuilder.Entity<ModuleRegistrationEntity>(entity =>
        {
            entity.ToTable("Modules");
            entity.HasKey(e => e.ModuleId);
            entity.Property(e => e.ModuleId).HasMaxLength(128);
            entity.Property(e => e.BaseAddress).IsRequired().HasMaxLength(512);
            entity.Property(e => e.ManifestJson).IsRequired();
            entity.Property(e => e.AiTrustTier).HasConversion<string>().HasMaxLength(32);
        });
    }
}
