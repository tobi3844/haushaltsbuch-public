namespace Haushalt.Core;

// Service contracts the app programs against. Implemented in Haushalt.Data.
// Semantics are specified in docs/core-api.md section 5.

public interface IAccountService
{
    Task<IReadOnlyList<Account>> ListAsync(bool includeArchived = false, CancellationToken ct = default);
    Task<Account> GetAsync(long id, CancellationToken ct = default);
    Task<Account> CreateAsync(AccountInput input, CancellationToken ct = default);
    Task<Account> UpdateAsync(long id, AccountInput input, CancellationToken ct = default);
    Task SetArchivedAsync(long id, bool archived, CancellationToken ct = default);
    Task ReorderAsync(IReadOnlyList<long> orderedIds, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task<long?> GetDefaultAccountIdAsync(CancellationToken ct = default);
    Task SetDefaultAccountAsync(long id, CancellationToken ct = default);
}

public interface ICategoryService
{
    Task<IReadOnlyList<Category>> ListAsync(CategoryKind? kind = null, bool includeArchived = false, CancellationToken ct = default);
    Task<Category> GetAsync(long id, CancellationToken ct = default);
    Task<Category> CreateAsync(CategoryInput input, CancellationToken ct = default);
    Task<Category> UpdateAsync(long id, CategoryInput input, CancellationToken ct = default);
    Task SetArchivedAsync(long id, bool archived, CancellationToken ct = default);
    Task ReorderAsync(CategoryKind kind, IReadOnlyList<long> orderedIds, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryChoice>> GetChoicesForEntryAsync(CategoryKind kind, CancellationToken ct = default);
}

public interface ITransactionService
{
    Task<TransactionItem> GetAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<TransactionItem>> QueryAsync(TransactionFilter filter, CancellationToken ct = default);
    Task<int> CountAsync(TransactionFilter filter, CancellationToken ct = default);
    Task<TransactionItem> CreateAsync(TransactionInput input, CancellationToken ct = default);
    Task<TransactionItem> UpdateAsync(long id, TransactionInput input, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task UndeleteAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<TagUsage>> ListTagsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> SuggestPayeesAsync(string prefix, int max = 10, CancellationToken ct = default);
}

public interface IReportService
{
    Task<IReadOnlyList<AccountBalance>> GetBalancesAsync(DateOnly? asOf = null, bool includeArchived = false, CancellationToken ct = default);
    Task<PeriodSummary> GetSummaryAsync(Period period, long? accountId = null, CancellationToken ct = default);
    Task<IReadOnlyList<MonthTotals>> GetMonthlyTotalsAsync(Period range, long? accountId = null, CancellationToken ct = default);
}

public interface IBackupService
{
    Task<string> CreateBackupAsync(string targetPath, CancellationToken ct = default);
    Task<string> CreateAutomaticBackupAsync(string reason, CancellationToken ct = default);
    IReadOnlyList<BackupFile> ListAutomaticBackups();
    Task<BackupFile?> RunScheduledBackupAsync(CancellationToken ct = default);
    Task<string> ExportBackupAsync(string targetPath, CancellationToken ct = default);
    Task<BackupStatus> GetStatusAsync(CancellationToken ct = default);
    Task<RestoreResult> RestoreAsync(string sourcePath, CancellationToken ct = default);
    Task ExportCsvAsync(Stream target, Period? period = null, CancellationToken ct = default);
}
