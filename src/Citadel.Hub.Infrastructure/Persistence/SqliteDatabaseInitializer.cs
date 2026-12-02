namespace Citadel.Hub.Infrastructure.Persistence;

/// <summary>
/// Handles safe SQLite database initialization and automatic pre-migration backups (<c>citadel.db.bak</c>).
/// </summary>
public static class SqliteDatabaseInitializer
{
    /// <summary>
    /// Creates a <c>.bak</c> copy of <paramref name="databasePath"/> if it already exists on disk.
    /// </summary>
    /// <param name="databasePath">Full path to the SQLite database file.</param>
    /// <returns>The backup file path if a backup was created; otherwise <c>null</c>.</returns>
    public static string? CreateBackupIfExists(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (!File.Exists(databasePath))
        {
            return null;
        }

        var backupPath = $"{databasePath}.bak";
        File.Copy(databasePath, backupPath, overwrite: true);
        return backupPath;
    }

    /// <summary>
    /// Backs up any existing database file and ensures the SQLite schema is created.
    /// </summary>
    public static async Task InitializeAsync(
        CitadelDbContext dbContext,
        string? databasePath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        if (!string.IsNullOrWhiteSpace(databasePath))
        {
            var dir = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            CreateBackupIfExists(databasePath);
        }

        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
    }
}
