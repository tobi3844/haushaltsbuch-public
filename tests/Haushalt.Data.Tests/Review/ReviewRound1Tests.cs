using Haushalt.Core;

namespace Haushalt.Data.Tests.Review;

// Review tests (agent C): transfers in reports, soft-delete filtering, search edges.
public class ReviewRound1Tests : IDisposable
{
    private readonly TestDb _t = new();
    private static readonly DateOnly Day = new(2026, 10, 15);

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Transfers_never_count_as_income_or_expense_in_any_report_view()
    {
        var giro = await _t.Account("Giro");
        var cash = await _t.Account("Bargeld");
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 50_000, giro, cash));
        var month = Period.MonthOf(Day);

        foreach (long? account in new long?[] { null, giro, cash })
        {
            var summary = await _t.Reports.GetSummaryAsync(month, account);
            Assert.Equal(0, summary.IncomeCents);
            Assert.Equal(0, summary.ExpenseCents);
            Assert.Empty(summary.Expenses);
            Assert.Empty(summary.Incomes);

            var totals = Assert.Single(await _t.Reports.GetMonthlyTotalsAsync(month, account));
            Assert.Equal(0, totals.IncomeCents);
            Assert.Equal(0, totals.ExpenseCents);
        }
    }

    [Fact]
    public async Task Transfer_is_listed_once_with_and_without_account_filter()
    {
        var giro = await _t.Account("Giro");
        var cash = await _t.Account("Bargeld");
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 50_000, giro, cash));

        Assert.Single(await _t.Transactions.QueryAsync(new TransactionFilter()));
        Assert.Single(await _t.Transactions.QueryAsync(new TransactionFilter { AccountId = giro }));
        Assert.Single(await _t.Transactions.QueryAsync(new TransactionFilter { AccountId = cash }));
        Assert.Equal(1, await _t.Transactions.CountAsync(new TransactionFilter { AccountId = cash }));
    }

    [Fact]
    public async Task Soft_deleted_incoming_transfer_does_not_change_the_target_balance()
    {
        var giro = await _t.Account("Giro", opening: 10_000);
        var cash = await _t.Account("Bargeld", opening: 1_000);
        var tx = await _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 5_000, giro, cash));
        await _t.Transactions.DeleteAsync(tx.Id);

        var balances = (await _t.Reports.GetBalancesAsync()).ToDictionary(b => b.AccountId, b => b.BalanceCents);

        Assert.Equal(10_000, balances[giro]);
        Assert.Equal(1_000, balances[cash]);
    }

    [Fact]
    public async Task Soft_deleted_rows_feed_no_suggestions_tag_counts_or_entry_choices()
    {
        var giro = await _t.Account();
        var food = await _t.Expense("Lebensmittel");
        var deleted = await _t.Transactions.CreateAsync(
            TransactionInput.Expense(TestDb.Today, 1_000, giro, food) with { Payee = "Geisterladen", Tags = ["urlaub"] });
        await _t.Transactions.DeleteAsync(deleted.Id);

        Assert.Empty(await _t.Transactions.SuggestPayeesAsync("Geist"));
        Assert.Equal(0, Assert.Single(await _t.Transactions.ListTagsAsync()).UseCount);
        var choice = Assert.Single(await _t.Categories.GetChoicesForEntryAsync(CategoryKind.Expense));
        Assert.Equal(0, choice.RecentUseCount);
        Assert.Null(choice.LastUsedOn);
        Assert.Equal(0, await _t.Transactions.CountAsync(new TransactionFilter()));
    }

    [Fact]
    public async Task Search_with_overlong_digit_string_does_not_throw()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 1_000, giro, food));

        var result = await _t.Transactions.QueryAsync(new TransactionFilter { Search = "999999999999999999999999999" });

        Assert.Empty(result);
    }

    [Fact]
    public async Task Amount_search_matches_the_exact_amount_only()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 1_250, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 12_500, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 125, giro, food));

        var hit = Assert.Single(await _t.Transactions.QueryAsync(new TransactionFilter { Search = "12,50" }));
        Assert.Equal(1_250, hit.AmountCents);
    }

    [Fact]
    public async Task Month_boundaries_are_inclusive_in_summary_and_monthly_totals()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 9, 30), 1, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 10, 1), 10, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 10, 31), 100, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 11, 1), 1_000, giro, food));
        var october = Period.Month(2026, 10);

        Assert.Equal(110, (await _t.Reports.GetSummaryAsync(october)).ExpenseCents);
        Assert.Equal(110, Assert.Single(await _t.Reports.GetMonthlyTotalsAsync(october)).ExpenseCents);
        Assert.Equal(2, await _t.Transactions.CountAsync(new TransactionFilter { Period = october }));
    }

    [Fact]
    public async Task Update_with_tags_null_replaces_tags_as_documented()
    {
        // core-api.md: UpdateAsync "ersetzt alle Felder inkl. Tags". Pins the contract the UI relies on.
        var giro = await _t.Account();
        var food = await _t.Expense();
        var tx = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 1_000, giro, food) with { Tags = ["a"] });

        var updated = await _t.Transactions.UpdateAsync(tx.Id, tx.ToInput() with { Note = "x" });

        Assert.Equal(["a"], updated.Tags);
    }
}
