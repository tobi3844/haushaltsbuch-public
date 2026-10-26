using Haushalt.Core;

namespace Haushalt.Import;

/// <summary>A data row from the export that passed format checks.</summary>
public sealed record ParsedRow(
    string Sheet,
    int RowNumber,
    TransactionKind Kind,
    DateOnly BookedOn,
    string Account,
    string? CounterAccount,
    string? Category,
    long AmountCents,
    string Currency,
    string? Tag,
    string? Note)
{
    /// <summary>Identifies the row content; source names are used so renaming via mapping keeps IDs stable.</summary>
    public string ContentKey =>
        string.Join('\u001f', BookedOn.ToString("yyyy-MM-dd"), Account, CounterAccount, Category, AmountCents, Currency, Tag, Note);
}

public enum IssueSeverity
{
    /// <summary>Row was not imported.</summary>
    Error,

    /// <summary>Row was imported, but something about it deserves attention.</summary>
    Warning,

    /// <summary>Row was not imported because it is already in the database.</summary>
    AlreadyPresent,
}

public sealed record ImportIssue(string Sheet, int RowNumber, IssueSeverity Severity, string Reason, string RawContent);

/// <summary>Structural problem with the export; the import aborts before touching the database.</summary>
public sealed class ExportFormatException(string message) : Exception(message);

public sealed class SheetStats
{
    public required string Sheet { get; init; }
    public required TransactionKind Kind { get; init; }
    public int DataRows { get; set; }
    public int ParsedRows { get; set; }
    public long ParsedSumCents { get; set; }
}

public sealed record ExportReadResult(
    IReadOnlyList<ParsedRow> Rows,
    IReadOnlyList<ImportIssue> Issues,
    IReadOnlyList<SheetStats> Sheets);
