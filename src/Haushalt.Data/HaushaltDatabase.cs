using Haushalt.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

/// <summary>
/// Location of the database file and the automatic backups. Hands out short-lived contexts;
/// services open one per call so that a restore can swap the file underneath.
/// </summary>
public sealed class HaushaltDatabase(string databasePath, string backupDirectory, TimeProvider clock)
{
    public string DatabasePath { get; } = Path.GetFullPath(databasePath);
    public string BackupDirectory { get; } = Path.GetFullPath(backupDirectory);
    public TimeProvider Clock { get; } = clock;

    internal DateTime UtcNow => Clock.GetUtcNow().UtcDateTime;

    internal DateOnly Today => DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);

    public HaushaltDbContext CreateContext() => HaushaltDbContext.Open(DatabasePath);

    /// <summary>Creates the file if needed and applies all pending migrations (E2).</summary>
    public async Task MigrateAsync(CancellationToken ct = default)
    {
        if (Path.GetDirectoryName(DatabasePath) is { Length: > 0 } dir)
            Directory.CreateDirectory(dir);
        await using var db = CreateContext();
        await db.Database.MigrateAsync(ct);
    }

    /// <summary>Closes pooled connections so the file can be copied over or deleted.</summary>
    internal static void ReleaseConnections() => SqliteConnection.ClearAllPools();
}
