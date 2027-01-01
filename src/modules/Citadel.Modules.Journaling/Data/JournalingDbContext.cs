using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Journaling.Data;

/// <summary>
/// SQLite database context for <c>Citadel.Modules.Journaling</c> (<c>journaling.db</c>).
/// </summary>
public sealed class JournalingDbContext : DbContext
{
    /// <summary>Initializes a new <see cref="JournalingDbContext"/>.</summary>
    public JournalingDbContext(DbContextOptions<JournalingDbContext> options) : base(options) { }

    /// <summary>Persisted private journal entries.</summary>
    public DbSet<JournalEntryEntity> Entries => Set<JournalEntryEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<JournalEntryEntity>(e =>
        {
            e.ToTable("JournalEntries");
            e.HasKey(x => x.Id);
            e.Property(x => x.Mood).HasConversion<string>().HasMaxLength(16);
        });
    }
}
