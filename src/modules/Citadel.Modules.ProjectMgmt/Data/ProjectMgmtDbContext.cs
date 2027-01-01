using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.ProjectMgmt.Data;

/// <summary>SQLite database context for <c>Citadel.Modules.ProjectMgmt</c> (<c>project-mgmt.db</c>).</summary>
public sealed class ProjectMgmtDbContext : DbContext
{
    /// <summary>Initializes a new <see cref="ProjectMgmtDbContext"/>.</summary>
    public ProjectMgmtDbContext(DbContextOptions<ProjectMgmtDbContext> options) : base(options) { }

    /// <summary>Persisted projects.</summary>
    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();

    /// <summary>Persisted project phases.</summary>
    public DbSet<PhaseEntity> Phases => Set<PhaseEntity>();

    /// <summary>Persisted phase tasks.</summary>
    public DbSet<ProjectTaskEntity> Tasks => Set<ProjectTaskEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProjectEntity>(e =>
        {
            e.ToTable("Projects");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<PhaseEntity>(e =>
        {
            e.ToTable("Phases");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<ProjectTaskEntity>(e =>
        {
            e.ToTable("Tasks");
            e.HasKey(x => x.Id);
            e.Property(x => x.ExecutionMode).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        });
    }
}
