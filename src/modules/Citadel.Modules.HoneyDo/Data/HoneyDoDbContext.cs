using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.HoneyDo.Data;

/// <summary>
/// SQLite database context for <c>Citadel.Modules.HoneyDo</c> (<c>honey-do.db</c>).
/// </summary>
public sealed class HoneyDoDbContext : DbContext
{
    /// <summary>Initializes a new <see cref="HoneyDoDbContext"/>.</summary>
    public HoneyDoDbContext(DbContextOptions<HoneyDoDbContext> options) : base(options) { }

    /// <summary>Persisted household chores.</summary>
    public DbSet<ChoreEntity> Chores => Set<ChoreEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChoreEntity>(e =>
        {
            e.ToTable("Chores");
            e.HasKey(x => x.Id);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        });
    }
}
