using Microsoft.EntityFrameworkCore;

namespace Citadel.Modules.Biometrics.Data;

/// <summary>
/// SQLite database context for <c>Citadel.Modules.Biometrics</c> (<c>biometrics.db</c>).
/// </summary>
public sealed class BiometricsDbContext : DbContext
{
    /// <summary>Initializes a new <see cref="BiometricsDbContext"/>.</summary>
    public BiometricsDbContext(DbContextOptions<BiometricsDbContext> options) : base(options) { }

    /// <summary>Persisted biometric telemetry check-ins.</summary>
    public DbSet<BiometricLogEntity> Logs => Set<BiometricLogEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BiometricLogEntity>(e =>
        {
            e.ToTable("BiometricLogs");
            e.HasKey(x => x.Id);
        });
    }
}
