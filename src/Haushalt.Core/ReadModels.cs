namespace Haushalt.Core;

// Read models returned by the services. See docs/core-api.md section 4.

public sealed record TransactionItem(
    long Id,
    DateOnly BookedOn,
    TransactionKind Kind,
    long AmountCents,
    long AccountId,
    string AccountName,
    long? CounterAccountId,
    string? CounterAccountName,
    long? CategoryId,
    string? CategoryName,
    string? CategoryColor,
    string? CategoryIcon,
    string? Payee,
    string? Note,
    IReadOnlyList<string> Tags)
{
    /// <summary>Income +, expense -, transfer 0.</summary>
    public long SignedCents => Kind switch
    {
        TransactionKind.Income => AmountCents,
        TransactionKind.Expense => -AmountCents,
        _ => 0,
    };

    /// <summary>Effect of this transaction on the balance of <paramref name="accountId"/>.</summary>
    public long SignedCentsFor(long accountId) => Kind switch
    {
        TransactionKind.Income when AccountId == accountId => AmountCents,
        TransactionKind.Expense when AccountId == accountId => -AmountCents,
        TransactionKind.Transfer when AccountId == accountId => -AmountCents,
        TransactionKind.Transfer when CounterAccountId == accountId => AmountCents,
        _ => 0,
    };

    public TransactionInput ToInput() =>
        new(Kind, BookedOn, AmountCents, AccountId, CounterAccountId, CategoryId, Payee, Note, Tags);
}

public sealed record AccountBalance(
    long AccountId, string Name, AccountType Type, bool IsArchived, int SortOrder, long BalanceCents);

public sealed record CategoryTotal(
    long CategoryId, string Name, string? Color, string? Icon, long AmountCents, int Count);

public sealed record PeriodSummary(
    Period Period,
    long IncomeCents,
    long ExpenseCents,
    IReadOnlyList<CategoryTotal> Expenses,
    IReadOnlyList<CategoryTotal> Incomes)
{
    public long NetCents => IncomeCents - ExpenseCents;
}

public sealed record MonthTotals(int Year, int Month, long IncomeCents, long ExpenseCents)
{
    public long NetCents => IncomeCents - ExpenseCents;
    public Period Period => Period.Month(Year, Month);
}

public sealed record CategoryChoice(Category Category, int RecentUseCount, DateOnly? LastUsedOn);

public sealed record TagUsage(string Name, int UseCount);

public sealed record TransactionFilter
{
    public Period? Period { get; init; }

    /// <summary>Matches the account or the counter account.</summary>
    public long? AccountId { get; init; }

    public long? CategoryId { get; init; }
    public TransactionKind? Kind { get; init; }
    public string? Search { get; init; }
    public int Skip { get; init; }
    public int? Take { get; init; }
}

public sealed record BackupFile(string Path, DateTime CreatedAtUtc, long SizeBytes)
{
    /// <summary>Slug from the file name, e.g. "taeglich" or "vor-restore".</summary>
    public string Reason { get; init; } = "";
}

public sealed record BackupStatus(
    BackupFile? LatestAutomatic,
    int AutomaticCount,
    long AutomaticBytes,
    DateTime? LastExportUtc,
    bool ExportRecommended,
    string SuggestedExportFileName);

public sealed record RestoreResult(string SafetyBackupPath, int TransactionCount);
