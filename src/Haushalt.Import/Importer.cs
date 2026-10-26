using System.Security.Cryptography;
using System.Text;
using Haushalt.Core;
using Haushalt.Data;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Import;

public sealed record ImportOptions(
    string InputPath,
    string DatabasePath,
    string MappingPath,
    string ErrorLogPath,
    string ReportPath,
    string BackupDirectory);

public sealed record ImportResult(
    ExportReadResult Export,
    IReadOnlyList<ImportIssue> Issues,
    int Inserted,
    int AlreadyPresent,
    IReadOnlyList<string> MappingAdditions,
    string? BackupPath,
    Reconciliation Reconciliation)
{
    public int Errors => Issues.Count(i => i.Severity == IssueSeverity.Error);
}

public static class Importer
{
    public const string ExternalIdPrefix = "xlsx";

    public static ImportResult Run(ImportOptions options, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;

        // Read and validate the whole export first; structural errors abort before the database is touched.
        var export = ExportReader.Read(options.InputPath);
        var issues = new List<ImportIssue>(export.Issues);

        var mapping = ImportMapping.Load(options.MappingPath);
        var additions = mapping.AddMissing(export.Rows);
        if (additions.Count > 0 || !File.Exists(options.MappingPath))
            mapping.Save(options.MappingPath);

        var backupPath = Backup(options, now);

        int inserted, alreadyPresent;
        using (var db = HaushaltDbContext.Open(options.DatabasePath))
        {
            db.Database.Migrate();
            (inserted, alreadyPresent) = Write(db, export.Rows, mapping, issues, now);
        }

        // Read-back runs on a fresh context so the report reflects what is actually stored.
        Reconciliation reconciliation;
        using (var db = HaushaltDbContext.Open(options.DatabasePath))
            reconciliation = Reconciliation.Build(db, export, issues);

        ErrorLog.Write(options.ErrorLogPath, issues);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(options.ReportPath))!);
        File.WriteAllText(options.ReportPath, reconciliation.ToMarkdown(options, now, backupPath));

        return new ImportResult(export, issues, inserted, alreadyPresent, additions, backupPath, reconciliation);
    }

    /// <summary>Import is a destructive action (guardrail): an existing database is copied first.</summary>
    private static string? Backup(ImportOptions options, DateTime now)
    {
        if (!File.Exists(options.DatabasePath))
            return null;

        Directory.CreateDirectory(options.BackupDirectory);
        var name = $"{Path.GetFileNameWithoutExtension(options.DatabasePath)}-{now:yyyyMMdd-HHmmss}-vor-import.db";
        var target = Path.Combine(options.BackupDirectory, name);
        File.Copy(options.DatabasePath, target, overwrite: false);
        return target;
    }

    private static (int Inserted, int AlreadyPresent) Write(
        HaushaltDbContext db, IReadOnlyList<ParsedRow> rows, ImportMapping mapping, List<ImportIssue> issues, DateTime now)
    {
        using var dbTransaction = db.Database.BeginTransaction();

        var accounts = UpsertAccounts(db, mapping, rows, now);
        var categories = UpsertCategories(db, mapping, rows, now);
        var tags = UpsertTags(db, rows);
        db.SaveChanges();

        var existingIds = db.Transactions
            .Where(t => t.ExternalId != null && t.ExternalId.StartsWith(ExternalIdPrefix + ":"))
            .Select(t => t.ExternalId!)
            .ToHashSet();

        var pendingTags = new List<(Transaction Transaction, Tag Tag)>();
        var inserted = 0;
        var alreadyPresent = 0;
        foreach (var (row, externalId) in AssignExternalIds(rows))
        {
            if (existingIds.Contains(externalId))
            {
                issues.Add(new ImportIssue(row.Sheet, row.RowNumber, IssueSeverity.AlreadyPresent, $"Bereits importiert ({externalId}).", ""));
                alreadyPresent++;
                continue;
            }

            Category? category = row.Category is null ? null : categories[(row.Kind, row.Category)];
            var transaction = new Transaction
            {
                BookedOn = row.BookedOn,
                Kind = row.Kind,
                AmountCents = row.AmountCents,
                AccountId = accounts[row.Account].Id,
                CounterAccountId = row.CounterAccount is null ? null : accounts[row.CounterAccount].Id,
                CategoryId = category?.Id,
                Note = row.Note,
                ExternalId = externalId,
                CreatedAt = now,
                UpdatedAt = now,
            };

            var violations = TransactionValidator.Validate(transaction, category?.Kind);
            if (violations.Count > 0)
            {
                issues.Add(new ImportIssue(row.Sheet, row.RowNumber, IssueSeverity.Error, string.Join(" ", violations), row.ContentKey.Replace('\u001f', '|')));
                continue;
            }

            db.Transactions.Add(transaction);
            if (row.Tag is not null)
                pendingTags.Add((transaction, tags[row.Tag]));
            inserted++;
        }

        db.SaveChanges();
        db.TransactionTags.AddRange(pendingTags.Select(p => new TransactionTag { TransactionId = p.Transaction.Id, TagId = p.Tag.Id }));
        db.SaveChanges();
        dbTransaction.Commit();

        return (inserted, alreadyPresent);
    }

    /// <summary>
    /// external_id = xlsx:&lt;kind&gt;:&lt;hash of content&gt;:&lt;n&gt;, where n numbers identical rows (1, 2, ...)
    /// so genuine duplicate bookings stay distinct and a re-import matches them again.
    /// </summary>
    public static IEnumerable<(ParsedRow Row, string ExternalId)> AssignExternalIds(IEnumerable<ParsedRow> rows)
    {
        var occurrences = new Dictionary<string, int>();
        foreach (var row in rows)
        {
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(row.ContentKey)))[..16];
            var key = $"{ExternalIdPrefix}:{row.Kind.ToString().ToLowerInvariant()}:{hash}";
            var n = occurrences[key] = occurrences.GetValueOrDefault(key) + 1;
            yield return (row, $"{key}:{n}");
        }
    }

    private static Dictionary<string, Account> UpsertAccounts(HaushaltDbContext db, ImportMapping mapping, IReadOnlyList<ParsedRow> rows, DateTime now)
    {
        var result = new Dictionary<string, Account>();
        var sources = rows.SelectMany(r => new[] { r.Account, r.CounterAccount }).OfType<string>().Distinct();
        foreach (var source in sources)
        {
            var map = mapping.Account(source);
            var opening = Money.ToCents(map.OpeningBalance);
            var account = FindAccount(db, map.Name);
            if (account is null && map.Name != source && FindAccount(db, source) is { } previous)
            {
                // Renamed in the mapping after an earlier import: rename instead of creating a second account.
                account = previous;
                account.Name = map.Name;
                account.UpdatedAt = now;
            }

            if (account is null)
            {
                account = new Account { Name = map.Name, Type = map.Type, OpeningBalanceCents = opening, CreatedAt = now, UpdatedAt = now };
                db.Accounts.Add(account);
            }
            else if (account.Type != map.Type || account.OpeningBalanceCents != opening)
            {
                // The mapping file is the place to correct type and opening balance (docs/offene-fragen.md F1/F2).
                account.Type = map.Type;
                account.OpeningBalanceCents = opening;
                account.UpdatedAt = now;
            }

            result[source] = account;
        }

        return result;
    }

    private static Dictionary<(TransactionKind, string), Category> UpsertCategories(HaushaltDbContext db, ImportMapping mapping, IReadOnlyList<ParsedRow> rows, DateTime now)
    {
        var result = new Dictionary<(TransactionKind, string), Category>();
        foreach (var (kind, source) in rows.Where(r => r.Category is not null).Select(r => (r.Kind, r.Category!)).Distinct())
        {
            var map = mapping.Category(kind, source);
            var category = FindCategory(db, map.Kind, map.Name);
            if (category is null && map.Name != source && FindCategory(db, map.Kind, source) is { } previous)
            {
                // Renamed in the mapping after an earlier import. Merging into an already existing
                // category is not handled here; that only works on a fresh database.
                category = previous;
                category.Name = map.Name;
                category.UpdatedAt = now;
            }

            if (category is null)
            {
                category = new Category { Name = map.Name, Kind = map.Kind, CreatedAt = now, UpdatedAt = now };
                db.Categories.Add(category);
            }

            result[(kind, source)] = category;
        }

        return result;
    }

    private static Account? FindAccount(HaushaltDbContext db, string name) =>
        db.Accounts.Local.FirstOrDefault(a => a.Name == name) ?? db.Accounts.FirstOrDefault(a => a.Name == name);

    private static Category? FindCategory(HaushaltDbContext db, CategoryKind kind, string name) =>
        db.Categories.Local.FirstOrDefault(c => c.Kind == kind && c.Name == name)
        ?? db.Categories.FirstOrDefault(c => c.Kind == kind && c.Name == name);

    private static Dictionary<string, Tag> UpsertTags(HaushaltDbContext db, IReadOnlyList<ParsedRow> rows)
    {
        var result = new Dictionary<string, Tag>();
        foreach (var name in rows.Select(r => r.Tag).OfType<string>().Distinct())
        {
            var tag = db.Tags.FirstOrDefault(t => t.Name == name);
            if (tag is null)
            {
                tag = new Tag { Name = name };
                db.Tags.Add(tag);
            }

            result[name] = tag;
        }

        return result;
    }
}
