using System.Globalization;
using ClosedXML.Excel;
using Haushalt.Core;

namespace Haushalt.Import;

/// <summary>
/// Reads the xlsx export of the old app (see docs/export-analyse.md).
/// Every data row ends up either as <see cref="ParsedRow"/> or as an <see cref="ImportIssue"/>.
/// </summary>
public static class ExportReader
{
    public const string ExpenseSheet = "Ausgaben";
    public const string IncomeSheet = "Einnahmen";
    public const string TransferSheet = "Überweisungen";

    private const int HeaderRow = 2;
    private const int FirstDataRow = 3;

    internal static readonly string[] BookingHeaders =
    [
        "Datum und Uhrzeit", "Kategorie", "Konto", "Betrag in Kontowährung", "Kontowährung",
        "Transaktionsbetrag in Transaktionswährung", "Transaktionswährung", "Tags", "Kommentar",
    ];

    internal static readonly string[] TransferHeaders =
    [
        "Datum und Uhrzeit", "Ausgehend", "Eingehend", "Betrag in ausgehender Währung", "Ausgehende Währung",
        "Betrag in eingehender Währung", "Eingehende Währung", "Kommentar",
    ];

    public static ExportReadResult Read(string path)
    {
        using var workbook = new XLWorkbook(path);

        var known = new[] { ExpenseSheet, IncomeSheet, TransferSheet };
        var unknown = workbook.Worksheets.Select(w => w.Name).Where(n => !known.Contains(n)).ToList();
        if (unknown.Count > 0)
            throw new ExportFormatException($"Unbekannte Blätter im Export: {string.Join(", ", unknown)}");

        var rows = new List<ParsedRow>();
        var issues = new List<ImportIssue>();
        var stats = new List<SheetStats>();

        stats.Add(ReadSheet(workbook, ExpenseSheet, TransactionKind.Expense, BookingHeaders, ParseBooking, rows, issues));
        stats.Add(ReadSheet(workbook, IncomeSheet, TransactionKind.Income, BookingHeaders, ParseBooking, rows, issues));
        stats.Add(ReadSheet(workbook, TransferSheet, TransactionKind.Transfer, TransferHeaders, ParseTransfer, rows, issues));

        return new ExportReadResult(rows, issues, stats);
    }

    private delegate ParsedRow? RowParser(IXLRow row, string sheet, TransactionKind kind, List<string> errors, List<string> warnings);

    private static SheetStats ReadSheet(
        XLWorkbook workbook, string sheetName, TransactionKind kind, string[] headers, RowParser parse,
        List<ParsedRow> rows, List<ImportIssue> issues)
    {
        if (!workbook.Worksheets.TryGetWorksheet(sheetName, out var sheet))
            throw new ExportFormatException($"Blatt '{sheetName}' fehlt im Export.");

        var actual = Enumerable.Range(1, Math.Max(headers.Length, LastColumn(sheet.Row(HeaderRow))))
            .Select(c => Text(sheet.Cell(HeaderRow, c)).Trim())
            .ToArray();
        if (!actual.SequenceEqual(headers))
            throw new ExportFormatException(
                $"Blatt '{sheetName}': unerwartete Spalten in Zeile {HeaderRow}.\n  erwartet: {string.Join(" | ", headers)}\n  gefunden: {string.Join(" | ", actual)}");

        var stats = new SheetStats { Sheet = sheetName, Kind = kind };
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        for (var r = FirstDataRow; r <= lastRow; r++)
        {
            var row = sheet.Row(r);
            var raw = string.Join(" | ", Enumerable.Range(1, Math.Max(headers.Length, LastColumn(row))).Select(c => Text(row.Cell(c))));
            stats.DataRows++;

            if (LastColumn(row) == 0)
            {
                issues.Add(new ImportIssue(sheetName, r, IssueSeverity.Error, "Leere Zeile innerhalb der Daten.", raw));
                continue;
            }

            var errors = new List<string>();
            var warnings = new List<string>();
            if (LastColumn(row) > headers.Length)
                errors.Add($"Unerwartete Daten rechts von Spalte {headers.Length}.");

            var parsed = parse(row, sheetName, kind, errors, warnings);
            if (errors.Count > 0 || parsed is null)
            {
                issues.Add(new ImportIssue(sheetName, r, IssueSeverity.Error, string.Join(" ", errors), raw));
                continue;
            }

            foreach (var w in warnings)
                issues.Add(new ImportIssue(sheetName, r, IssueSeverity.Warning, w, raw));

            rows.Add(parsed);
            stats.ParsedRows++;
            stats.ParsedSumCents += parsed.AmountCents;
        }

        return stats;
    }

    private static ParsedRow? ParseBooking(IXLRow row, string sheet, TransactionKind kind, List<string> errors, List<string> warnings)
    {
        var date = ReadDate(row.Cell(1), errors, warnings);
        var category = Required(row.Cell(2), "Kategorie", errors);
        var account = Required(row.Cell(3), "Konto", errors);
        var amount = ReadAmount(row.Cell(4), "Betrag", errors);
        var currency = ReadCurrency(row.Cell(5), "Kontowährung", errors);
        CheckSameAmount(row.Cell(6), row.Cell(7), amount, "Transaktionsbetrag", errors);
        var tag = Optional(row.Cell(8));
        var note = Optional(row.Cell(9));

        return errors.Count > 0
            ? null
            : new ParsedRow(sheet, row.RowNumber(), kind, date!.Value, account!, null, category, amount!.Value, currency!, tag, note);
    }

    private static ParsedRow? ParseTransfer(IXLRow row, string sheet, TransactionKind kind, List<string> errors, List<string> warnings)
    {
        var date = ReadDate(row.Cell(1), errors, warnings);
        var from = Required(row.Cell(2), "Ausgehend", errors);
        var to = Required(row.Cell(3), "Eingehend", errors);
        var amount = ReadAmount(row.Cell(4), "Betrag ausgehend", errors);
        var currency = ReadCurrency(row.Cell(5), "Ausgehende Währung", errors);
        CheckSameAmount(row.Cell(6), row.Cell(7), amount, "Betrag eingehend", errors);
        var note = Optional(row.Cell(8));

        return errors.Count > 0
            ? null
            : new ParsedRow(sheet, row.RowNumber(), kind, date!.Value, from!, to, null, amount!.Value, currency!, null, note);
    }

    private static DateOnly? ReadDate(IXLCell cell, List<string> errors, List<string> warnings)
    {
        var value = cell.Value;
        DateTime? dt = value.Type switch
        {
            XLDataType.DateTime => value.GetDateTime(),
            XLDataType.Number => FromSerial(value.GetNumber()),
            _ => null,
        };

        if (dt is null)
        {
            errors.Add($"Datum ist kein Excel-Datum: '{Text(cell)}'.");
            return null;
        }

        if (dt.Value.TimeOfDay != TimeSpan.Zero)
            warnings.Add($"Uhrzeit {dt.Value:HH:mm:ss} verworfen, nur das Datum wird übernommen.");

        return DateOnly.FromDateTime(dt.Value);
    }

    private static DateTime? FromSerial(double serial)
    {
        try { return DateTime.FromOADate(serial); }
        catch (ArgumentException) { return null; }
    }

    private static long? ReadAmount(IXLCell cell, string label, List<string> errors)
    {
        if (cell.Value.Type != XLDataType.Number)
        {
            errors.Add($"{label} ist keine Zahl: '{Text(cell)}'.");
            return null;
        }

        // decimal(double) keeps 15 significant digits, which is exact for any amount stored with two decimals.
        var value = (decimal)cell.Value.GetNumber();
        if (!Money.TryToCents(value, out var cents))
        {
            errors.Add($"{label} {value.ToString(CultureInfo.InvariantCulture)} hat mehr als zwei Nachkommastellen.");
            return null;
        }

        return cents;
    }

    private static string? ReadCurrency(IXLCell cell, string label, List<string> errors)
    {
        var currency = Text(cell).Trim();
        if (!string.Equals(currency, "EUR", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"{label} '{currency}' wird nicht unterstützt (nur EUR).");
            return null;
        }

        return "EUR";
    }

    // The second amount/currency pair must be empty or identical to the first; otherwise a conversion was involved.
    private static void CheckSameAmount(IXLCell amountCell, IXLCell currencyCell, long? expected, string label, List<string> errors)
    {
        if (IsEmpty(amountCell) && IsEmpty(currencyCell))
            return;

        var amountErrors = new List<string>();
        var amount = ReadAmount(amountCell, label, amountErrors);
        var currencyErrors = new List<string>();
        ReadCurrency(currencyCell, label + " Währung", currencyErrors);
        if (amountErrors.Count > 0 || currencyErrors.Count > 0 || amount != expected)
            errors.Add($"{label} weicht ab ('{Text(amountCell)} {Text(currencyCell)}'); Fremdwährungen werden nicht unterstützt.");
    }

    private static string? Required(IXLCell cell, string label, List<string> errors)
    {
        var text = Text(cell);
        if (string.IsNullOrWhiteSpace(text))
        {
            errors.Add($"{label} fehlt.");
            return null;
        }

        return text;
    }

    // Kept verbatim (including surrounding whitespace) so the import stays lossless.
    private static string? Optional(IXLCell cell)
    {
        var text = Text(cell);
        return text.Length == 0 ? null : text;
    }

    // The export writes empty strings instead of blank cells, so emptiness is decided on the text.
    private static bool IsEmpty(IXLCell cell) => Text(cell).Length == 0;

    private static int LastColumn(IXLRow row) =>
        row.CellsUsed().Where(c => !IsEmpty(c)).Select(c => c.Address.ColumnNumber).DefaultIfEmpty(0).Max();

    private static string Text(IXLCell cell)
    {
        var value = cell.Value;
        return value.Type switch
        {
            XLDataType.Blank => "",
            XLDataType.Text => value.GetText(),
            XLDataType.Number => value.GetNumber().ToString(CultureInfo.InvariantCulture),
            XLDataType.DateTime => value.GetDateTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            _ => value.ToString(CultureInfo.InvariantCulture),
        };
    }
}
