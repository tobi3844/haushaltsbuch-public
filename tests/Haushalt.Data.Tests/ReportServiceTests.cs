using Haushalt.Core;

namespace Haushalt.Data.Tests;

public class ReportServiceTests : IDisposable
{
    private readonly TestDb _t = new();

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Invariant5_balance_from_opening_income_expense_and_transfers()
    {
        var giro = await _t.Account("Giro", opening: 100_000);
        var cash = await _t.Account("Bargeld", opening: 5_000);
        var food = await _t.Expense();
        var salary = await _t.Income();
        var day = new DateOnly(2026, 10, 1);
        await _t.Transactions.CreateAsync(TransactionInput.Income(day, 250_000, giro, salary));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(day, 4_719, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(day, 20_000, giro, cash));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(day, 1_345, cash, food));
        var deleted = await _t.Transactions.CreateAsync(TransactionInput.Expense(day, 99_999, giro, food));
        await _t.Transactions.DeleteAsync(deleted.Id);

        var balances = (await _t.Reports.GetBalancesAsync()).ToDictionary(b => b.AccountId, b => b.BalanceCents);

        Assert.Equal(100_000 + 250_000 - 4_719 - 20_000, balances[giro]);
        Assert.Equal(5_000 + 20_000 - 1_345, balances[cash]);
        // Transfers cancel out in the total.
        Assert.Equal(105_000 + 250_000 - 4_719 - 1_345, balances.Values.Sum());
    }

    [Fact]
    public async Task Balance_as_of_is_inclusive()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 31), 100, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 4, 1), 200, giro, food));

        Assert.Equal(0, (await _t.Reports.GetBalancesAsync(new DateOnly(2026, 3, 30))).Single().BalanceCents);
        Assert.Equal(-100, (await _t.Reports.GetBalancesAsync(new DateOnly(2026, 3, 31))).Single().BalanceCents);
        Assert.Equal(-300, (await _t.Reports.GetBalancesAsync(new DateOnly(2026, 4, 1))).Single().BalanceCents);
    }

    [Fact]
    public async Task Archived_accounts_are_listed_only_on_request()
    {
        await _t.Account();
        var old = await _t.Account("Alt");
        await _t.Accounts.SetArchivedAsync(old, true);

        Assert.Single(await _t.Reports.GetBalancesAsync());
        Assert.Equal(2, (await _t.Reports.GetBalancesAsync(includeArchived: true)).Count);
    }

    [Fact]
    public async Task Sql_balances_match_the_reference_calculator_on_random_data()
    {
        var rng = new Random(4711);
        var accounts = new List<long>();
        for (var i = 0; i < 4; i++)
            accounts.Add(await _t.Account($"K{i}", opening: rng.Next(-50_000, 50_000)));
        var expense = await _t.Expense();
        var income = await _t.Income();

        for (var i = 0; i < 300; i++)
        {
            var day = new DateOnly(2025, 1, 1).AddDays(rng.Next(0, 600));
            var cents = rng.Next(1, 500_000);
            var a = accounts[rng.Next(accounts.Count)];
            var input = rng.Next(3) switch
            {
                0 => TransactionInput.Expense(day, cents, a, expense),
                1 => TransactionInput.Income(day, cents, a, income),
                _ => TransactionInput.Transfer(day, cents, a, accounts.First(x => x != a)),
            };
            var item = await _t.Transactions.CreateAsync(input);
            if (rng.Next(10) == 0)
                await _t.Transactions.DeleteAsync(item.Id);
        }

        await using var db = _t.Database.CreateContext();
        var rows = db.Transactions.ToList();
        foreach (var asOf in new DateOnly?[] { null, new DateOnly(2025, 6, 30), new DateOnly(2026, 1, 1) })
        {
            var balances = await _t.Reports.GetBalancesAsync(asOf);
            foreach (var account in db.Accounts.ToList())
                Assert.Equal(BalanceCalculator.BalanceCents(account, rows, asOf), balances.Single(b => b.AccountId == account.Id).BalanceCents);
        }
    }

    [Fact]
    public async Task Summary_counts_only_income_and_expense_within_the_month()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();
        var fun = await _t.Expense("Unterhaltung");
        var salary = await _t.Income();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 2, 28), 999, giro, food)); // before
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 1), 1_000, giro, food)); // first day
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 31), 500, cash, food)); // last day
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 15), 2_000, giro, fun));
        await _t.Transactions.CreateAsync(TransactionInput.Income(new DateOnly(2026, 3, 10), 300_000, giro, salary));
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(new DateOnly(2026, 3, 12), 50_000, giro, cash)); // never income/expense
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 4, 1), 777, giro, food)); // after

        var summary = await _t.Reports.GetSummaryAsync(Period.Month(2026, 3));

        Assert.Equal(300_000, summary.IncomeCents);
        Assert.Equal(3_500, summary.ExpenseCents);
        Assert.Equal(296_500, summary.NetCents);
        Assert.Equal(
            [new CategoryTotal(fun, "Unterhaltung", null, null, 2_000, 1), new CategoryTotal(food, "Lebensmittel", null, null, 1_500, 2)],
            summary.Expenses);
        Assert.Equal(300_000, summary.Incomes.Single().AmountCents);

        var giroOnly = await _t.Reports.GetSummaryAsync(Period.Month(2026, 3), giro);
        Assert.Equal(3_000, giroOnly.ExpenseCents);
        var cashOnly = await _t.Reports.GetSummaryAsync(Period.Month(2026, 3), cash);
        Assert.Equal(0, cashOnly.IncomeCents); // incoming transfer is not income
        Assert.Equal(500, cashOnly.ExpenseCents);
    }

    [Fact]
    public async Task Summary_keeps_rows_without_category_in_the_totals()
    {
        var giro = await _t.Account();
        await using (var db = _t.Database.CreateContext())
        {
            // Not creatable through the services; guards against data from elsewhere silently vanishing.
            db.Transactions.Add(new Transaction
            {
                BookedOn = new DateOnly(2026, 3, 1), Kind = TransactionKind.Expense, AmountCents = 123, AccountId = giro,
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var summary = await _t.Reports.GetSummaryAsync(Period.Month(2026, 3));
        Assert.Equal(123, summary.ExpenseCents);
        Assert.Equal(ReportService.UncategorizedId, summary.Expenses.Single().CategoryId);
    }

    [Fact]
    public async Task Monthly_totals_cover_every_month_newest_first_including_empty_ones()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();
        var salary = await _t.Income();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2023, 12, 31), 100, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2024, 1, 1), 200, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Income(new DateOnly(2024, 2, 29), 5_000, giro, salary));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2024, 3, 1), 300, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(new DateOnly(2024, 2, 10), 9_999, giro, cash));

        var totals = await _t.Reports.GetMonthlyTotalsAsync(Period.Between(new DateOnly(2023, 12, 1), new DateOnly(2024, 4, 30)));

        Assert.Equal(
            [
                new MonthTotals(2024, 4, 0, 0),
                new MonthTotals(2024, 3, 0, 300),
                new MonthTotals(2024, 2, 5_000, 0),
                new MonthTotals(2024, 1, 0, 200),
                new MonthTotals(2023, 12, 0, 100),
            ],
            totals);
    }

    [Fact]
    public async Task Monthly_totals_count_only_days_inside_a_partial_range()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 9), 100, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 10), 200, giro, food));

        var totals = await _t.Reports.GetMonthlyTotalsAsync(Period.Between(new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 20)));
        Assert.Equal([new MonthTotals(2026, 3, 0, 200)], totals);
    }

    [Fact]
    public async Task Large_sums_stay_exact_in_cents()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        // 0.10 + 0.20 must be exactly 0.30, also after many additions.
        for (var i = 0; i < 1000; i++)
            await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 1, 1), i % 2 == 0 ? 10 : 20, giro, food));

        var summary = await _t.Reports.GetSummaryAsync(Period.Year(2026));
        Assert.Equal(15_000, summary.ExpenseCents);
        Assert.Equal(150.00m, Money.FromCents(summary.ExpenseCents));
    }
}
