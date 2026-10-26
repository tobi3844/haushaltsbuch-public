using ClosedXML.Excel;
using Haushalt.Import;
using Microsoft.Data.Sqlite;

namespace Haushalt.Import.Tests;

/// <summary>Builds xlsx files shaped like the old app's export, inside a temporary directory.</summary>
public sealed class TestExport : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "haushalt-tests", Guid.NewGuid().ToString("N"));

    public TestExport() => Directory.CreateDirectory(_dir);

    public List<object?[]> Expenses { get; } = [];
    public List<object?[]> Incomes { get; } = [];
    public List<object?[]> Transfers { get; } = [];
    public string[] ExpenseHeaders { get; set; } = ExportReader.BookingHeaders;
    public string? ExtraSheet { get; set; }

    public ImportOptions Options => new(
        Path.Combine(_dir, "export.xlsx"),
        Path.Combine(_dir, "haushalt.db"),
        Path.Combine(_dir, "mapping.json"),
        Path.Combine(_dir, "import-fehler.csv"),
        Path.Combine(_dir, "abgleich.md"),
        Path.Combine(_dir, "backups"));

    /// <summary>A booking row; empty optional columns are written as empty strings like the real export does.</summary>
    public static object?[] Booking(object? date, string category, object? amount, string note = "", string tag = "", string currency = "EUR", string account = "Startseite") =>
        [date, category, account, amount, currency, "", "", tag, note];

    public static object?[] Transfer(object? date, string from, string to, object? amount, string note = "") =>
        [date, from, to, amount, "EUR", "", "", note];

    public ImportResult Import(DateTime? now = null)
    {
        Save();
        return Importer.Run(Options, now);
    }

    public void Save()
    {
        using var wb = new XLWorkbook();
        Fill(wb.AddWorksheet(ExportReader.ExpenseSheet), "Ausgaben Liste", ExpenseHeaders, Expenses);
        Fill(wb.AddWorksheet(ExportReader.IncomeSheet), "Einkommen Liste", ExportReader.BookingHeaders, Incomes);
        Fill(wb.AddWorksheet(ExportReader.TransferSheet), "Überweisung Liste", ExportReader.TransferHeaders, Transfers);
        if (ExtraSheet is not null)
            wb.AddWorksheet(ExtraSheet);
        wb.SaveAs(Options.InputPath);
    }

    private static void Fill(IXLWorksheet sheet, string title, string[] headers, List<object?[]> rows)
    {
        sheet.Cell(1, 1).Value = title;
        for (var c = 0; c < headers.Length; c++)
            sheet.Cell(2, c + 1).Value = headers[c];
        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                var cell = sheet.Cell(r + 3, c + 1);
                switch (rows[r][c])
                {
                    case null: break;
                    case DateTime d: cell.Value = d; break;
                    case double d: cell.Value = d; break;
                    case int i: cell.Value = i; break;
                    case string s: cell.Value = s; break;
                    default: throw new NotSupportedException(rows[r][c]!.GetType().Name);
                }
            }
        }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }
}
