using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Planner.Data;

/// <summary>
/// SQLite database context for <c>Citadel.Modules.Planner</c> (<c>planner.db</c>).
/// </summary>
public sealed class PlannerDbContext : DbContext
{
    /// <summary>Initializes a new <see cref="PlannerDbContext"/>.</summary>
    public PlannerDbContext(DbContextOptions<PlannerDbContext> options) : base(options) { }

    /// <summary>Persisted planner tasks (held indefinitely for history and trends).</summary>
    public DbSet<PlannerTaskEntity> Tasks => Set<PlannerTaskEntity>();

    /// <summary>Persisted daily habits and streaks.</summary>
    public DbSet<HabitEntity> Habits => Set<HabitEntity>();

    /// <summary>Persisted RPG skill XP totals.</summary>
    public DbSet<SkillEntity> Skills => Set<SkillEntity>();

    /// <summary>Persisted scheduled timeline blocks.</summary>
    public DbSet<TimeBlockEntity> TimeBlocks => Set<TimeBlockEntity>();

    /// <summary>Persisted concurrent project tracks for focus rotation.</summary>
    public DbSet<ProjectTrackEntity> Projects => Set<ProjectTrackEntity>();

    /// <summary>Persisted processed external event IDs for idempotency.</summary>
    public DbSet<ProcessedEventEntity> ProcessedEvents => Set<ProcessedEventEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlannerTaskEntity>(e =>
        {
            e.ToTable("Tasks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Scope).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Impact).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<HabitEntity>(e =>
        {
            e.ToTable("Habits");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<SkillEntity>(e =>
        {
            e.ToTable("Skills");
            e.HasKey(x => x.Name);
        });

        modelBuilder.Entity<TimeBlockEntity>(e =>
        {
            e.ToTable("TimeBlocks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Bandwidth).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Recurrence).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<ProjectTrackEntity>(e =>
        {
            e.ToTable("Projects");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<ProcessedEventEntity>(e =>
        {
            e.ToTable("ProcessedEvents");
            e.HasKey(x => x.EventId);
        });
    }
}
