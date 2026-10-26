using System.Globalization;
using System.Text;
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

    public Task<string> CreateAutomaticBackupAsync(string reason, CancellationToken ct = default)
    {
        Directory.CreateDirectory(database.BackupDirectory);
        var stamp = database.UtcNow.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        var slug = Slug(reason);
        var path = Path.Combine(database.BackupDirectory, $"{AutomaticPrefix}{stamp}-{slug}.db");
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(database.BackupDirectory, $"{AutomaticPrefix}{stamp}-{slug}-{n}.db");
        return CreateBackupAsync(path, ct);
    }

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
                return new BackupFile(path, DateTime.SpecifyKind(created, DateTimeKind.Utc), new FileInfo(path).Length);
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
        var safety = await CreateAutomaticBackupAsync("vor-restore", ct);

        HaushaltDatabase.ReleaseConnections();
        using (var from = Open(source, readOnly: true))
        using (var to = Open(database.DatabasePath, readOnly: false))
            from.BackupDatabase(to);
        HaushaltDatabase.ReleaseConnections();

        // Older backups are brought up to the current schema.
        await database.MigrateAsync(ct);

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
        return connection;
    }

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
