using System.Globalization;
using System.Text;
using Haushalt.Core;
using Haushalt.Data;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Import;

/// <summary>Figures read back from the database after the import, compared against the export.</summary>
public sealed class Reconciliation
{
    public sealed record YearRow(int Year, int Count, long IncomeCents, long ExpenseCents, int TransferCount);
    public sealed record AccountRow(string Name, AccountType Type, long OpeningCents, long BalanceCents, int Count);
    public sealed record CategoryRow(string Name, CategoryKind Kind, IReadOnlyDictionary<int, long> CentsPerYear, long TotalCents, int Count);
    public sealed record SourceCheck(string Sheet, int DataRows, int NotImported, int ExpectedCount, long ExpectedCents, int DbCount, long DbCents)
    {
        public bool Ok => ExpectedCount == DbCount && ExpectedCents == DbCents;
    }

    public required int TotalCount { get; init; }
    public required IReadOnlyList<YearRow> Years { get; init; }
    public required IReadOnlyList<AccountRow> Accounts { get; init; }
    public required IReadOnlyList<CategoryRow> Categories { get; init; }
    public required IReadOnlyList<SourceCheck> Checks { get; init; }
    public required int ErrorCount { get; init; }
    public required int WarningCount { get; init; }

    public bool AllChecksOk => Checks.All(c => c.Ok) && ErrorCount == 0;

    public static Reconciliation Build(HaushaltDbContext db, ExportReadResult export, IReadOnlyList<ImportIssue> issues)
    {
        var transactions = db.Transactions.AsNoTracking().Where(t => t.DeletedAt == null).ToList();
        var accounts = db.Accounts.AsNoTracking().OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ToList();
        var categories = db.Categories.AsNoTracking().ToDictionary(c => c.Id);

        var years = transactions
            .GroupBy(t => t.BookedOn.Year)
            .OrderBy(g => g.Key)
            .Select(g => new YearRow(
                g.Key,
                g.Count(),
                g.Where(t => t.Kind == TransactionKind.Income).Sum(t => t.AmountCents),
                g.Where(t => t.Kind == TransactionKind.Expense).Sum(t => t.AmountCents),
                g.Count(t => t.Kind == TransactionKind.Transfer)))
            .ToList();

        var accountRows = accounts
            .Select(a => new AccountRow(
                a.Name, a.Type, a.OpeningBalanceCents,
                BalanceCalculator.BalanceCents(a, transactions),
                transactions.Count(t => t.AccountId == a.Id || t.CounterAccountId == a.Id)))
            .ToList();

        var categoryRows = transactions
            .Where(t => t.CategoryId is not null)
            .GroupBy(t => categories[t.CategoryId!.Value])
            .Select(g => new CategoryRow(
                g.Key.Name, g.Key.Kind,
                g.GroupBy(t => t.BookedOn.Year).ToDictionary(y => y.Key, y => y.Sum(t => t.AmountCents)),
                g.Sum(t => t.AmountCents),
                g.Count()))
            .OrderBy(c => c.Kind).ThenByDescending(c => c.TotalCents)
            .ToList();

        // Export side: every parsed row minus rows rejected later by the domain validator.
        var rejected = issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => (i.Sheet, i.RowNumber)).ToHashSet();
        var checks = export.Sheets.Select(s =>
        {
            var expected = export.Rows.Where(r => r.Sheet == s.Sheet && !rejected.Contains((r.Sheet, r.RowNumber))).ToList();
            var prefix = $"{Importer.ExternalIdPrefix}:{s.Kind.ToString().ToLowerInvariant()}:";
            var stored = transactions.Where(t => t.ExternalId != null && t.ExternalId.StartsWith(prefix)).ToList();
            return new SourceCheck(
                s.Sheet, s.DataRows, issues.Count(i => i.Sheet == s.Sheet && i.Severity == IssueSeverity.Error),
                expected.Count, expected.Sum(r => r.AmountCents), stored.Count, stored.Sum(t => t.AmountCents));
        }).ToList();

        return new Reconciliation
        {
            TotalCount = transactions.Count,
            Years = years,
            Accounts = accountRows,
            Categories = categoryRows,
            Checks = checks,
            ErrorCount = issues.Count(i => i.Severity == IssueSeverity.Error),
            WarningCount = issues.Count(i => i.Severity == IssueSeverity.Warning),
        };
    }

    public string ToMarkdown(ImportOptions options, DateTime nowUtc, string? backupPath)
    {
        static string M(long cents) => Money.Format(cents);
        static string N(int n) => n.ToString("#,##0", CultureInfo.GetCultureInfo("de-DE"));

        var sb = new StringBuilder();
        sb.AppendLine("# Abgleich Import Altapp → SQLite");
        sb.AppendLine();
        sb.AppendLine("Automatisch erzeugt von `Haushalt.Import`. Nicht von Hand bearbeiten, sondern Import erneut ausführen.");
        sb.AppendLine();
        sb.AppendLine($"- Lauf: {nowUtc:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine($"- Quelle: `{Rel(options.InputPath)}`");
        sb.AppendLine($"- Datenbank: `{Rel(options.DatabasePath)}`");
        sb.AppendLine($"- Fehlerprotokoll: `{Rel(options.ErrorLogPath)}` ({N(ErrorCount)} nicht importiert, {N(WarningCount)} Warnungen)");
        sb.AppendLine($"- Backup vor dem Import: {(backupPath is null ? "keins (Datenbank war neu)" : $"`{Rel(backupPath)}`")}");
        sb.AppendLine($"- Ergebnis: **{(AllChecksOk ? "Export und Datenbank stimmen überein" : "ABWEICHUNG, siehe unten")}**");
        sb.AppendLine();

        sb.AppendLine("## Export gegen Datenbank");
        sb.AppendLine();
        sb.AppendLine("| Blatt | Datenzeilen | nicht importiert | erwartet | Summe Export | in DB | Summe DB | Status |");
        sb.AppendLine("|---|--:|--:|--:|--:|--:|--:|---|");
        foreach (var c in Checks)
            sb.AppendLine($"| {c.Sheet} | {N(c.DataRows)} | {N(c.NotImported)} | {N(c.ExpectedCount)} | {M(c.ExpectedCents)} | {N(c.DbCount)} | {M(c.DbCents)} | {(c.Ok ? "OK" : "**ABWEICHUNG**")} |");
        sb.AppendLine();

        sb.AppendLine("## Buchungen je Jahr");
        sb.AppendLine();
        sb.AppendLine("| Jahr | Buchungen | Einnahmen | Ausgaben | Saldo | Umbuchungen |");
        sb.AppendLine("|---|--:|--:|--:|--:|--:|");
        foreach (var y in Years)
            sb.AppendLine($"| {y.Year} | {N(y.Count)} | {M(y.IncomeCents)} | {M(y.ExpenseCents)} | {M(y.IncomeCents - y.ExpenseCents)} | {N(y.TransferCount)} |");
        var income = Years.Sum(y => y.IncomeCents);
        var expense = Years.Sum(y => y.ExpenseCents);
        sb.AppendLine($"| **Gesamt** | **{N(TotalCount)}** | **{M(income)}** | **{M(expense)}** | **{M(income - expense)}** | **{N(Years.Sum(y => y.TransferCount))}** |");
        sb.AppendLine();

        sb.AppendLine("## Endsaldo je Konto");
        sb.AppendLine();
        sb.AppendLine("| Konto | Typ | Anfangssaldo | Buchungen | Endsaldo |");
        sb.AppendLine("|---|---|--:|--:|--:|");
        foreach (var a in Accounts)
            sb.AppendLine($"| {a.Name} | {a.Type.ToString().ToLowerInvariant()} | {M(a.OpeningCents)} | {N(a.Count)} | **{M(a.BalanceCents)}** |");
        sb.AppendLine();
        sb.AppendLine("Der Anfangssaldo ist nicht Teil des Exports und kommt aus `data/mapping.json` (siehe `docs/offene-fragen.md`, F2).");
        sb.AppendLine();

        var yearList = Years.Select(y => y.Year).ToList();
        foreach (var kind in new[] { CategoryKind.Expense, CategoryKind.Income })
        {
            sb.AppendLine($"## {(kind == CategoryKind.Expense ? "Ausgaben" : "Einnahmen")} je Kategorie und Jahr");
            sb.AppendLine();
            sb.AppendLine($"| Kategorie | {string.Join(" | ", yearList)} | Gesamt | Buchungen |");
            sb.AppendLine($"|---|{string.Concat(yearList.Select(_ => "--:|"))}--:|--:|");
            foreach (var c in Categories.Where(c => c.Kind == kind))
                sb.AppendLine($"| {c.Name} | {string.Join(" | ", yearList.Select(y => c.CentsPerYear.TryGetValue(y, out var v) ? M(v) : ""))} | {M(c.TotalCents)} | {N(c.Count)} |");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string Rel(string path) => Path.GetRelativePath(Directory.GetCurrentDirectory(), path).Replace('\\', '/');
}
