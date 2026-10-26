using Haushalt.Core;
using Haushalt.Data;
using Microsoft.EntityFrameworkCore;
using static Haushalt.Import.Tests.TestExport;

namespace Haushalt.Import.Tests;

public class ImporterTests : IDisposable
{
    private static readonly DateTime D1 = new(2025, 3, 1);
    private static readonly DateTime D2 = new(2025, 3, 2);
    private readonly TestExport _export = new();

    public void Dispose() => _export.Dispose();

    private HaushaltDbContext Db() => HaushaltDbContext.Open(_export.Options.DatabasePath);

    [Fact]
    public void Imports_expenses_and_incomes_with_exact_cents()
    {
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 43.21));
        _export.Expenses.Add(Booking(D1, "Freizeit", 65.40));
        _export.Incomes.Add(Booking(D2, "Gehaltsabrechnung", 1234.56));

        var result = _export.Import();

        Assert.Equal(3, result.Inserted);
        Assert.Equal(0, result.Errors);
        using var db = Db();
        Assert.Equal(new long[] { 4321, 6540 }, db.Transactions.Where(t => t.Kind == TransactionKind.Expense).Select(t => t.AmountCents).OrderBy(c => c).ToArray());
        Assert.Equal(123456, db.Transactions.Single(t => t.Kind == TransactionKind.Income).AmountCents);
        Assert.Equal(new DateOnly(2025, 3, 2), db.Transactions.Single(t => t.Kind == TransactionKind.Income).BookedOn);
        Assert.True(result.Reconciliation.AllChecksOk);
    }

    [Fact]
    public void Import_is_idempotent()
    {
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 13.45));
        _export.Expenses.Add(Booking(D2, "Café", 3.2, tag: "Bistro"));
        _export.Incomes.Add(Booking(D2, "Zinserträge", 0.06));

        var first = _export.Import();
        var second = _export.Import();

        Assert.Equal(3, first.Inserted);
        Assert.Equal(0, second.Inserted);
        Assert.Equal(3, second.AlreadyPresent);
        Assert.All(second.Issues, i => Assert.Equal(IssueSeverity.AlreadyPresent, i.Severity));
        using var db = Db();
        Assert.Equal(3, db.Transactions.Count());
        Assert.Equal(1, db.Accounts.Count());
        Assert.Equal(3, db.Categories.Count());
        Assert.Equal(1, db.Tags.Count());
        Assert.Equal(1, db.TransactionTags.Count());
    }

    [Fact]
    public void Extended_export_adds_only_new_rows()
    {
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 13.45));
        _export.Import();

        _export.Expenses.Insert(0, Booking(D2, "Lebensmittel", 8.99));
        var second = _export.Import();

        Assert.Equal(1, second.Inserted);
        Assert.Equal(1, second.AlreadyPresent);
        using var db = Db();
        Assert.Equal(2, db.Transactions.Count());
    }

    [Fact]
    public void Identical_rows_are_kept_as_separate_bookings_and_stay_idempotent()
    {
        for (var i = 0; i < 3; i++)
            _export.Expenses.Add(Booking(D1, "Unterhaltung", 2.99));

        Assert.Equal(3, _export.Import().Inserted);
        Assert.Equal(0, _export.Import().Inserted);

        using var db = Db();
        var ids = db.Transactions.Select(t => t.ExternalId).ToList();
        Assert.Equal(3, ids.Distinct().Count());
    }

    [Fact]
    public void Every_rejected_row_is_logged_with_a_reason()
    {
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 10.0));          // row 3: ok
        _export.Expenses.Add(Booking("gestern", "Lebensmittel", 10.0));   // row 4: date as text
        _export.Expenses.Add(Booking(D1, "Lebensmittel", "10,00"));       // row 5: amount as text
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 10.005));        // row 6: fraction of a cent
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 10.0, currency: "USD")); // row 7: currency
        _export.Expenses.Add(Booking(D1, "", 10.0));                      // row 8: no category
        _export.Expenses.Add([null, "", "", null, "", "", "", "", ""]);   // row 9: empty row
        _export.Expenses.Add(Booking(D1, "Lebensmittel", -5.0));          // row 10: invariant 1
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 0.0));           // row 11: invariant 1
        var foreign = Booking(D1, "Urlaub", 10.0);
        foreign[5] = 11.5;
        foreign[6] = "USD";
        _export.Expenses.Add(foreign);                                     // row 12: foreign currency
        var extra = Booking(D1, "Lebensmittel", 1.0).Append("?").ToArray();
        _export.Expenses.Add(extra);                                       // row 13: unexpected column
        _export.Expenses.Add(Booking(D2, "Lebensmittel", 20.0));          // row 14: ok

        var result = _export.Import();

        var errors = result.Issues.Where(i => i.Severity == IssueSeverity.Error).ToList();
        Assert.Equal(Enumerable.Range(4, 10).ToArray(), errors.Select(e => e.RowNumber).Order().ToArray());
        Assert.All(errors, e => Assert.False(string.IsNullOrWhiteSpace(e.Reason)));
        Assert.Equal(2, result.Inserted);

        // Nothing is skipped silently: every data row is either imported or logged.
        var sheet = result.Export.Sheets.Single(s => s.Sheet == ExportReader.ExpenseSheet);
        Assert.Equal(sheet.DataRows, result.Inserted + errors.Count);

        var log = File.ReadAllLines(_export.Options.ErrorLogPath);
        Assert.Equal(1 + errors.Count, log.Length);
        Assert.Contains(log, l => l.Contains("\"Ausgaben\";9;"));
    }

    [Fact]
    public void Reconciliation_excludes_rejected_rows_and_still_matches()
    {
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 10.0));
        _export.Expenses.Add(Booking(D1, "Lebensmittel", -5.0));

        var result = _export.Import();

        var check = result.Reconciliation.Checks.Single(c => c.Sheet == ExportReader.ExpenseSheet);
        Assert.True(check.Ok);
        Assert.Equal(1, check.NotImported);
        Assert.False(result.Reconciliation.AllChecksOk); // errors exist, so the run is not clean
    }

    [Fact]
    public void Time_of_day_is_dropped_with_a_warning()
    {
        _export.Expenses.Add(Booking(new DateTime(2025, 3, 1, 18, 30, 0), "Café", 3.2));

        var result = _export.Import();

        Assert.Equal(1, result.Inserted);
        Assert.Single(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var db = Db();
        Assert.Equal(new DateOnly(2025, 3, 1), db.Transactions.Single().BookedOn);
    }

    [Fact]
    public void Notes_are_kept_verbatim()
    {
        _export.Expenses.Add(Booking(D1, "Essen auswärts", 12.80, note: " Pizza und Cola \n2x "));
        _export.Expenses.Add(Booking(D1, "Essen auswärts", 9.0));

        _export.Import();

        using var db = Db();
        var notes = db.Transactions.OrderBy(t => t.AmountCents).Select(t => t.Note).ToList();
        Assert.Equal([null, " Pizza und Cola \n2x "], notes);
    }

    [Fact]
    public void Wrong_headers_abort_before_the_database_is_created()
    {
        _export.ExpenseHeaders = ["Datum", "Kategorie", "Konto", "Betrag", "Kontowährung", "x", "y", "Tags", "Kommentar"];
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 10.0));

        Assert.Throws<ExportFormatException>(() => _export.Import());
        Assert.False(File.Exists(_export.Options.DatabasePath));
    }

    [Fact]
    public void Unknown_sheet_aborts_the_import()
    {
        _export.ExtraSheet = "Budgets";
        Assert.Throws<ExportFormatException>(() => _export.Import());
    }

    [Fact]
    public void Transfers_are_imported_between_two_accounts()
    {
        _export.Transfers.Add(Transfer(D1, "Giro", "Sparbuch", 100.0));

        var result = _export.Import();

        Assert.Equal(1, result.Inserted);
        using var db = Db();
        var t = db.Transactions.Single();
        var giro = db.Accounts.Single(a => a.Name == "Giro");
        var savings = db.Accounts.Single(a => a.Name == "Sparbuch");
        Assert.Equal(TransactionKind.Transfer, t.Kind);
        Assert.Equal(giro.Id, t.AccountId);
        Assert.Equal(savings.Id, t.CounterAccountId);
        Assert.Null(t.CategoryId);
        Assert.Equal(-10000, result.Reconciliation.Accounts.Single(a => a.Name == "Giro").BalanceCents);
        Assert.Equal(10000, result.Reconciliation.Accounts.Single(a => a.Name == "Sparbuch").BalanceCents);
    }

    [Fact]
    public void Transfer_to_the_same_account_is_rejected_by_invariant_2()
    {
        _export.Transfers.Add(Transfer(D1, "Giro", "Giro", 100.0));

        var result = _export.Import();

        Assert.Equal(0, result.Inserted);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Reason.Contains("identischem Konto"));
    }

    [Fact]
    public void Mapping_renames_merges_and_sets_opening_balance()
    {
        _export.Expenses.Add(Booking(D1, "Ausgehen", 6.15));
        _export.Expenses.Add(Booking(D1, "Getränke", 0.47));
        _export.Import();

        var mapping = ImportMapping.Load(_export.Options.MappingPath);
        mapping.Accounts.Single().Name = "Girokonto";
        mapping.Accounts.Single().Type = AccountType.Bank;
        mapping.Accounts.Single().OpeningBalance = 1000.50m;
        foreach (var c in mapping.Categories)
            c.Name = "Getränke";
        mapping.Save(_export.Options.MappingPath);

        // Fresh database, so the edited mapping applies from the start.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_export.Options.DatabasePath);
        var result = _export.Import();

        using var db = Db();
        var account = db.Accounts.Single();
        Assert.Equal("Girokonto", account.Name);
        Assert.Equal(AccountType.Bank, account.Type);
        Assert.Equal(100050, account.OpeningBalanceCents);
        Assert.Equal("Getränke", db.Categories.Single().Name);
        Assert.Equal(100050 - 615 - 47, result.Reconciliation.Accounts.Single().BalanceCents);
    }

    [Fact]
    public void Renaming_in_mapping_after_import_renames_existing_account_and_category()
    {
        _export.Expenses.Add(Booking(D1, "Ausgehen", 6.15));
        _export.Import();

        var mapping = ImportMapping.Load(_export.Options.MappingPath);
        mapping.Accounts.Single().Name = "Hauptkonto";
        mapping.Categories.Single().Name = "Getränke";
        mapping.Save(_export.Options.MappingPath);
        var second = _export.Import();

        Assert.Equal(0, second.Inserted);
        using var db = Db();
        Assert.Equal("Hauptkonto", db.Accounts.Single().Name);
        Assert.Equal("Getränke", db.Categories.Single().Name);
        Assert.Equal(-615, second.Reconciliation.Accounts.Single().BalanceCents);
    }

    [Fact]
    public void Existing_database_is_backed_up_before_import()
    {
        _export.Expenses.Add(Booking(D1, "Lebensmittel", 10.0));
        var first = _export.Import(new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc));
        var second = _export.Import(new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));

        Assert.Null(first.BackupPath);
        Assert.NotNull(second.BackupPath);
        Assert.True(File.Exists(second.BackupPath));
    }

    [Fact]
    public void Report_contains_counts_sums_and_balances()
    {
        _export.Expenses.Add(Booking(new DateTime(2024, 5, 1), "Lebensmittel", 10.0));
        _export.Expenses.Add(Booking(new DateTime(2025, 5, 1), "Lebensmittel", 20.0));
        _export.Incomes.Add(Booking(new DateTime(2025, 6, 1), "Gehaltsabrechnung", 100.0));

        var result = _export.Import();
        var report = File.ReadAllText(_export.Options.ReportPath);

        Assert.Equal([(2024, 1, 0L, 1000L), (2025, 2, 10000L, 2000L)],
            result.Reconciliation.Years.Select(y => (y.Year, y.Count, y.IncomeCents, y.ExpenseCents)).ToArray());
        Assert.Contains("| 2025 | 2 | 100,00 € | 20,00 € |", report);
        Assert.Contains("| Startseite | other | 0,00 € | 3 | **70,00 €** |", report);
    }
}
