using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Haushalt.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

/// <summary>
/// File backups via the SQLite online backup API (consistent even while the app has the file open),
/// restore with validation and an automatic safety backup, and CSV export.
/// </summary>
public sealed class BackupService(HaushaltDatabase database) : IBackupService
{
    internal const string AutomaticPrefix = "haushalt-";
    public const string DailyReason = "taeglich";
    public const int ExportReminderDays = 14;
    private const string TimestampFormat = "yyyyMMdd-HHmmss";
    private static readonly byte[] SqliteHeader = "SQLite format 3\0"u8.ToArray();
    private static readonly string[] RequiredTables = ["__EFMigrationsHistory", "accounts", "categories", "transactions"];

    public Task<string> CreateBackupAsync(string targetPath, CancellationToken ct = default)
    {
        var target = Path.GetFullPath(targetPath);
        if (string.Equals(target, database.DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Backup target must differ from the database file.", nameof(targetPath));
        if (!File.Exists(database.DatabasePath))
            throw new InvalidOperationException("Database does not exist yet; call MigrateAsync first.");
        if (Path.GetDirectoryName(target) is { Length: > 0 } dir)
            Directory.CreateDirectory(dir);

        ct.ThrowIfCancellationRequested();
        using (var source = Open(database.DatabasePath, readOnly: true))
        using (var destination = Open(target, readOnly: false))
            source.BackupDatabase(destination);

        return Task.FromResult(target);
    }

    public async Task<string> CreateAutomaticBackupAsync(string reason, CancellationToken ct = default)
    {
        var path = await CreateAutomaticCoreAsync(reason, ct);
        ApplyRetention();
        return path;
    }

    /// <summary>
    /// Daily backup: at most one per local day, and none if the data is byte-identical to the newest automatic backup.
    /// Call at app start and when the app returns to the foreground.
    /// </summary>
    public async Task<BackupFile?> RunScheduledBackupAsync(CancellationToken ct = default)
    {
        if (!File.Exists(database.DatabasePath))
            return null;

        var existing = ListAutomaticBackups();
        var today = database.Today;
        if (existing.Any(b => b.Reason == DailyReason && LocalDate(b.CreatedAtUtc) == today))
            return null;

        var path = await CreateAutomaticCoreAsync(DailyReason, ct);
        if (existing.FirstOrDefault() is { } newest && Hash(newest.Path) == Hash(path))
        {
            File.Delete(path);
            path = null;
        }

        ApplyRetention();
        return path is null ? null : ListAutomaticBackups().Single(b => b.Path == path);
    }

    /// <summary>Backup meant to leave the device (share, USB, PC). Remembers when and what was exported.</summary>
    public async Task<string> ExportBackupAsync(string targetPath, CancellationToken ct = default)
    {
        var path = await CreateBackupAsync(targetPath, ct);
        Directory.CreateDirectory(database.BackupDirectory);
        var state = new ExportState(database.UtcNow, Hash(path));
        await File.WriteAllTextAsync(ExportStatePath, JsonSerializer.Serialize(state), ct);
        return path;
    }

    public async Task<BackupStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var backups = ListAutomaticBackups();
        var export = ReadExportState();
        return new BackupStatus(
            backups.FirstOrDefault(),
            backups.Count,
            backups.Sum(b => b.SizeBytes),
            export?.LastExportUtc,
            await IsExportRecommendedAsync(export, ct),
            $"Haushaltsbuch-{database.Today:yyyy-MM-dd}.db");
    }

    /// <summary>
    /// Automatic backups live on the device and die with it. Recommend an export when there is data that was never
    /// exported, or when the last export is older than <see cref="ExportReminderDays"/> days and the data changed since.
    /// </summary>
    private async Task<bool> IsExportRecommendedAsync(ExportState? export, CancellationToken ct)
    {
        if (!File.Exists(database.DatabasePath))
            return false;
        await using (var db = database.CreateContext())
        {
            if (!await db.Accounts.AnyAsync(ct) && !await db.Transactions.AnyAsync(ct))
                return false;
        }

        if (export is null)
            return true;
        if (database.UtcNow - export.LastExportUtc < TimeSpan.FromDays(ExportReminderDays))
            return false;

        var snapshot = Path.Combine(database.BackupDirectory, "status-snapshot.tmp");
        try
        {
            await CreateBackupAsync(snapshot, ct);
            return Hash(snapshot) != export.Sha256;
        }
        finally
        {
            File.Delete(snapshot);
        }
    }

    private Task<string> CreateAutomaticCoreAsync(string reason, CancellationToken ct)
    {
        Directory.CreateDirectory(database.BackupDirectory);
        var stamp = database.UtcNow.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        var slug = Slug(reason);
        var path = Path.Combine(database.BackupDirectory, $"{AutomaticPrefix}{stamp}-{slug}.db");
        // Slugs never contain '_', so the collision counter stays separable from the reason.
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(database.BackupDirectory, $"{AutomaticPrefix}{stamp}-{slug}_{n}.db");
        return CreateBackupAsync(path, ct);
    }

    private void ApplyRetention()
    {
        foreach (var backup in BackupRetention.SelectForDeletion(ListAutomaticBackups(), database.UtcNow, database.Clock.LocalTimeZone))
        {
            try
            {
                File.Delete(backup.Path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Pruning is housekeeping: a locked old backup must not fail the new one. The next run retries.
            }
        }
    }

    private DateOnly LocalDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, database.Clock.LocalTimeZone));

    private string ExportStatePath => Path.Combine(database.BackupDirectory, "export-state.json");

    private ExportState? ReadExportState()
    {
        if (!File.Exists(ExportStatePath))
            return null;
        try
        {
            return JsonSerializer.Deserialize<ExportState>(File.ReadAllText(ExportStatePath));
        }
        catch (JsonException)
        {
            // A corrupt state file only means "no export known", which errs on the side of reminding.
            return null;
        }
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private sealed record ExportState(DateTime LastExportUtc, string Sha256);

    public IReadOnlyList<BackupFile> ListAutomaticBackups()
    {
        if (!Directory.Exists(database.BackupDirectory))
            return [];

        return Directory.EnumerateFiles(database.BackupDirectory, AutomaticPrefix + "*.db")
            .Select(path =>
            {
                var name = Path.GetFileName(path);
                var created = name.Length >= AutomaticPrefix.Length + TimestampFormat.Length
                              && DateTime.TryParseExact(name.Substring(AutomaticPrefix.Length, TimestampFormat.Length), TimestampFormat,
                                  CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var stamp)
                    ? stamp
                    : File.GetLastWriteTimeUtc(path);
                var reasonStart = AutomaticPrefix.Length + TimestampFormat.Length + 1;
                var reason = name.Length > reasonStart + ".db".Length ? name[reasonStart..^".db".Length].Split('_')[0] : "";
                return new BackupFile(path, DateTime.SpecifyKind(created, DateTimeKind.Utc), new FileInfo(path).Length) { Reason = reason };
            })
            .OrderByDescending(b => b.CreatedAtUtc)
            .ThenByDescending(b => b.Path, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<RestoreResult> RestoreAsync(string sourcePath, CancellationToken ct = default)
    {
        var source = Path.GetFullPath(sourcePath);
        if (string.Equals(source, database.DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidBackupException("Die gewählte Datei ist die aktuelle Datenbank.");

        Validate(source);

        // Destructive action: always keep the current state first (briefing section 5).
        if (!File.Exists(database.DatabasePath))
            await database.MigrateAsync(ct);
        // No retention yet: the source may itself be an automatic backup that pruning would delete (R1).
        var safety = await CreateAutomaticCoreAsync(BackupRetention.SafetyPrefix + "restore", ct);

        HaushaltDatabase.ReleaseConnections();
        using (var from = Open(source, readOnly: true))
        using (var to = Open(database.DatabasePath, readOnly: false))
            from.BackupDatabase(to);
        HaushaltDatabase.ReleaseConnections();

        // Older backups are brought up to the current schema.
        await database.MigrateAsync(ct);
        ApplyRetention();

        await using var db = database.CreateContext();
        var count = await TransactionQueries.Live(db).CountAsync(ct);
        return new RestoreResult(safety, count);
    }

    public async Task ExportCsvAsync(Stream target, Period? period = null, CancellationToken ct = default)
    {
        List<TransactionItem> items;
        await using (var db = database.CreateContext())
        {
            var query = TransactionQueries.Filter(db, new TransactionFilter { Period = period });
            items = (await TransactionQueries.ToItemsAsync(db, query, ct))
                .OrderBy(i => i.BookedOn).ThenBy(i => i.Id).ToList();
        }

        await using var writer = new StreamWriter(target, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true);
        writer.NewLine = "\r\n";
        await writer.WriteLineAsync(Csv.Line("Datum", "Art", "Betrag", "Konto", "Gegenkonto", "Kategorie", "Tags", "Empfänger", "Notiz"));
        foreach (var i in items)
        {
            ct.ThrowIfCancellationRequested();
            await writer.WriteLineAsync(Csv.Line(
                i.BookedOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                i.Kind switch
                {
                    TransactionKind.Expense => "Ausgabe",
                    TransactionKind.Income => "Einnahme",
                    _ => "Umbuchung",
                },
                Money.FromCents(i.AmountCents).ToString("0.00", CultureInfo.GetCultureInfo("de-DE")),
                i.AccountName,
                i.CounterAccountName,
                i.CategoryName,
                string.Join(", ", i.Tags),
                i.Payee,
                i.Note));
        }

        await writer.FlushAsync(ct);
    }

    private void Validate(string path)
    {
        if (!File.Exists(path))
            throw new InvalidBackupException("Die Backup-Datei existiert nicht.");

        var header = new byte[SqliteHeader.Length];
        using (var file = File.OpenRead(path))
        {
            if (file.Read(header, 0, header.Length) != header.Length || !header.AsSpan().SequenceEqual(SqliteHeader))
                throw new InvalidBackupException("Die Datei ist keine SQLite-Datenbank.");
        }

        List<string> applied;
        try
        {
            using var connection = Open(path, readOnly: true);
            if (Scalar(connection, "PRAGMA integrity_check") is not "ok")
                throw new InvalidBackupException("Die Backup-Datei ist beschädigt (Integritätsprüfung fehlgeschlagen).");

            var tables = Strings(connection, "SELECT name FROM sqlite_master WHERE type = 'table'");
            if (RequiredTables.Any(t => !tables.Contains(t)))
                throw new InvalidBackupException("Die Datei ist keine Haushaltsbuch-Datenbank.");

            applied = Strings(connection, "SELECT MigrationId FROM __EFMigrationsHistory");
        }
        catch (SqliteException ex)
        {
            throw new InvalidBackupException($"Die Backup-Datei kann nicht gelesen werden: {ex.Message}");
        }
        finally
        {
            HaushaltDatabase.ReleaseConnections();
        }

        using var db = database.CreateContext();
        var known = db.Database.GetMigrations().ToHashSet(StringComparer.Ordinal);
        if (applied.Any(m => !known.Contains(m)))
            throw new InvalidBackupException("Das Backup stammt aus einer neueren App-Version. Bitte zuerst die App aktualisieren.");
    }

    private static SqliteConnection Open(string path, bool readOnly)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString());
        connection.Open();
        // BackupDatabase calls sqlite3_backup_step without Microsoft.Data.Sqlite's busy retry,
        // so a momentary lock would surface as SQLITE_BUSY. Let SQLite wait instead.
        Scalar(connection, $"PRAGMA busy_timeout = {BusyTimeoutMs}");
        return connection;
    }

    private const int BusyTimeoutMs = 5000;

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    private static List<string> Strings(SqliteConnection connection, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        var result = new List<string>();
        while (reader.Read())
            result.Add(reader.GetString(0));
        return result;
    }

    private static string Slug(string reason)
    {
        var chars = reason.Trim().ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        var slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "backup" : slug[..Math.Min(slug.Length, 40)];
    }
}

internal static class Csv
{
    public static string Line(params string?[] fields) => string.Join(';', fields.Select(Field));

    public static string Field(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return "";
        return value.IndexOfAny([';', '"', '\r', '\n']) >= 0 || value != value.Trim()
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}
