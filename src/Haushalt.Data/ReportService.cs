using Haushalt.Core;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

/// <summary>
/// Balances and period aggregates, summed in SQLite on <see cref="long"/> cents.
/// Transfers move money between accounts and never count as income or expense.
/// </summary>
public sealed class ReportService(HaushaltDatabase database) : IReportService
{
    /// <summary>CategoryId of the bucket for income/expense rows without category (the services never create such rows).</summary>
    public const long UncategorizedId = 0;

    public async Task<IReadOnlyList<AccountBalance>> GetBalancesAsync(DateOnly? asOf = null, bool includeArchived = false, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var accounts = await db.Accounts.AsNoTracking().Where(a => includeArchived || !a.IsArchived).ToListAsync(ct);

        var live = TransactionQueries.Live(db);
        if (asOf is { } until)
            live = live.Where(t => t.BookedOn <= until);

        // Invariant 5: own side of every kind, plus the incoming side of transfers.
        var own = await live
            .GroupBy(t => new { t.AccountId, t.Kind })
            .Select(g => new { g.Key.AccountId, g.Key.Kind, Sum = g.Sum(t => t.AmountCents) })
            .ToListAsync(ct);
        var incoming = await live
            .Where(t => t.Kind == TransactionKind.Transfer && t.CounterAccountId != null)
            .GroupBy(t => t.CounterAccountId!.Value)
            .Select(g => new { AccountId = g.Key, Sum = g.Sum(t => t.AmountCents) })
            .ToDictionaryAsync(x => x.AccountId, x => x.Sum, ct);

        var delta = new Dictionary<long, long>();
        foreach (var row in own)
        {
            var signed = row.Kind == TransactionKind.Income ? row.Sum : -row.Sum;
            delta[row.AccountId] = checked(delta.GetValueOrDefault(row.AccountId) + signed);
        }

        foreach (var (accountId, sum) in incoming)
            delta[accountId] = checked(delta.GetValueOrDefault(accountId) + sum);

        return accounts
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Name, Names.Comparer)
            .Select(a => new AccountBalance(a.Id, a.Name, a.Type, a.IsArchived, a.SortOrder,
                checked(a.OpeningBalanceCents + delta.GetValueOrDefault(a.Id))))
            .ToList();
    }

    public async Task<PeriodSummary> GetSummaryAsync(Period period, long? accountId = null, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var rows = await IncomeAndExpense(db, period, accountId)
            .GroupBy(t => new { t.Kind, t.CategoryId })
            .Select(g => new { g.Key.Kind, g.Key.CategoryId, Sum = g.Sum(t => t.AmountCents), Count = g.Count() })
            .ToListAsync(ct);

        var categoryIds = rows.Where(r => r.CategoryId != null).Select(r => r.CategoryId!.Value).ToList();
        var categories = await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

        List<CategoryTotal> Totals(TransactionKind kind) => rows
            .Where(r => r.Kind == kind)
            .Select(r =>
            {
                if (r.CategoryId is not { } id)
                    return new CategoryTotal(UncategorizedId, "Ohne Kategorie", null, null, r.Sum, r.Count);
                var c = categories[id];
                return new CategoryTotal(c.Id, c.Name, c.Color, c.Icon, r.Sum, r.Count);
            })
            .OrderByDescending(t => t.AmountCents)
            .ThenBy(t => t.Name, Names.Comparer)
            .ToList();

        var expenses = Totals(TransactionKind.Expense);
        var incomes = Totals(TransactionKind.Income);
        return new PeriodSummary(period, Sum(incomes), Sum(expenses), expenses, incomes);
    }

    public async Task<IReadOnlyList<MonthTotals>> GetMonthlyTotalsAsync(Period range, long? accountId = null, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        // Grouped per day in SQL, folded into months here: avoids relying on date-part translation.
        var days = await IncomeAndExpense(db, range, accountId)
            .GroupBy(t => new { t.BookedOn, t.Kind })
            .Select(g => new { g.Key.BookedOn, g.Key.Kind, Sum = g.Sum(t => t.AmountCents) })
            .ToListAsync(ct);

        var result = new List<MonthTotals>();
        for (var month = Period.MonthOf(range.To); month.To >= range.From; month = month.PreviousMonth())
        {
            var inMonth = days.Where(d => month.Contains(d.BookedOn)).ToList();
            result.Add(new MonthTotals(month.From.Year, month.From.Month,
                inMonth.Where(d => d.Kind == TransactionKind.Income).Aggregate(0L, (s, d) => checked(s + d.Sum)),
                inMonth.Where(d => d.Kind == TransactionKind.Expense).Aggregate(0L, (s, d) => checked(s + d.Sum))));
        }

        return result;
    }

    private static IQueryable<Transaction> IncomeAndExpense(HaushaltDbContext db, Period period, long? accountId)
    {
        var query = TransactionQueries.Live(db)
            .Where(t => t.Kind != TransactionKind.Transfer)
            .Where(t => t.BookedOn >= period.From && t.BookedOn <= period.To);
        if (accountId is { } id)
            query = query.Where(t => t.AccountId == id);
        return query;
    }

    private static long Sum(IEnumerable<CategoryTotal> totals) => totals.Aggregate(0L, (s, t) => checked(s + t.AmountCents));
}
