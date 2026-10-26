using Haushalt.Core;

namespace Haushalt.Data.Tests;

public class TransactionServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private static readonly DateOnly Day = new(2026, 10, 1);

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Creates_and_reads_back_an_expense_with_names_resolved()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();

        var created = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 4321, giro, food) with { Note = "Bistro" });

        var item = await _t.Transactions.GetAsync(created.Id);
        Assert.Equal(TransactionKind.Expense, item.Kind);
        Assert.Equal(4321, item.AmountCents);
        Assert.Equal("Giro", item.AccountName);
        Assert.Equal("Lebensmittel", item.CategoryName);
        Assert.Equal("Bistro", item.Note);
        Assert.Equal(Day, item.BookedOn);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Invariant1_rejects_non_positive_amounts(long cents)
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Expense(Day, cents, giro, food)));
    }

    [Fact]
    public async Task Invariant2_transfer_needs_a_different_counter_account_and_no_category()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(new TransactionInput(TransactionKind.Transfer, Day, 100, giro)));
        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 100, giro, giro)));
        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 100, giro, cash) with { CategoryId = food }));

        var ok = await _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 100, giro, cash));
        Assert.Equal("Bargeld", ok.CounterAccountName);
        Assert.Null(ok.CategoryId);
    }

    [Fact]
    public async Task Invariant3_expense_and_income_have_no_counter_account()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food) with { CounterAccountId = cash }));
        Assert.Contains(ex.Errors, e => e.Contains("Gegenkonto"));
    }

    [Fact]
    public async Task Invariant4_category_kind_must_match()
    {
        var giro = await _t.Account();
        var salary = await _t.Income();
        var food = await _t.Expense();

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, salary)));
        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Income(Day, 100, giro, food)));
    }

    [Fact]
    public async Task Expense_without_category_or_with_unknown_references_is_rejected()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(new TransactionInput(TransactionKind.Expense, Day, 100, giro)));
        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, 999, food)));
        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, 999)));
        Assert.Equal(0, await _t.Transactions.CountAsync(new TransactionFilter()));
    }

    [Fact]
    public async Task Archived_references_cannot_be_used_newly_but_may_stay_on_edit()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        var created = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food));
        await _t.Accounts.SetArchivedAsync(giro, true);
        await _t.Categories.SetArchivedAsync(food, true);

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food)));

        var updated = await _t.Transactions.UpdateAsync(created.Id, created.ToInput() with { AmountCents = 250 });
        Assert.Equal(250, updated.AmountCents);
    }

    [Fact]
    public async Task Note_and_payee_are_stored_verbatim()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        const string note = "  Einkauf\nmit Umbruch  ";

        var item = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food) with { Note = note, Payee = " Bistro " });
        Assert.Equal(note, item.Note);
        Assert.Equal(" Bistro ", item.Payee);

        var empty = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food) with { Note = "" });
        Assert.Null(empty.Note);
    }

    [Fact]
    public async Task Tags_are_normalized_reused_case_insensitively_and_replaced_on_update()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();

        var first = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food) with { Tags = [" Bistro ", "bistro", "", "Bio"] });
        Assert.Equal(["Bio", "Bistro"], first.Tags);

        var second = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food) with { Tags = ["BISTRO"] });
        Assert.Equal(["Bistro"], second.Tags);

        var updated = await _t.Transactions.UpdateAsync(first.Id, first.ToInput() with { Tags = ["Kiosk", "Bio"] });
        Assert.Equal(["Bio", "Kiosk"], updated.Tags);

        var tags = await _t.Transactions.ListTagsAsync();
        Assert.Equal([new TagUsage("Bio", 1), new TagUsage("Bistro", 1), new TagUsage("Kiosk", 1)], tags);
    }

    [Fact]
    public async Task Update_can_change_kind_and_validates_again()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();
        var created = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food));

        var transfer = await _t.Transactions.UpdateAsync(created.Id, TransactionInput.Transfer(Day, 100, giro, cash));
        Assert.Equal(TransactionKind.Transfer, transfer.Kind);
        Assert.Null(transfer.CategoryId);

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Transactions.UpdateAsync(created.Id, TransactionInput.Transfer(Day, 100, giro, giro)));
        Assert.Equal(cash, (await _t.Transactions.GetAsync(created.Id)).CounterAccountId);
    }

    [Fact]
    public async Task Soft_delete_hides_everywhere_and_undelete_restores()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        var created = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 700, giro, food));

        await _t.Transactions.DeleteAsync(created.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => _t.Transactions.GetAsync(created.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => _t.Transactions.UpdateAsync(created.Id, created.ToInput()));
        await Assert.ThrowsAsync<NotFoundException>(() => _t.Transactions.DeleteAsync(created.Id));
        Assert.Empty(await _t.Transactions.QueryAsync(new TransactionFilter()));
        Assert.Equal(0, (await _t.Reports.GetBalancesAsync()).Single().BalanceCents);
        Assert.Equal(0, (await _t.Reports.GetSummaryAsync(Period.MonthOf(Day))).ExpenseCents);

        await _t.Transactions.UndeleteAsync(created.Id);
        Assert.Equal(-700, (await _t.Reports.GetBalancesAsync()).Single().BalanceCents);
        await Assert.ThrowsAsync<NotFoundException>(() => _t.Transactions.UndeleteAsync(999));
    }

    [Fact]
    public async Task Query_orders_newest_first_and_pages()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        for (var i = 1; i <= 5; i++)
            await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 1, i), i, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 1, 5), 6, giro, food));

        var all = await _t.Transactions.QueryAsync(new TransactionFilter());
        Assert.Equal([6L, 5, 4, 3, 2, 1], all.Select(i => i.AmountCents));

        var page = await _t.Transactions.QueryAsync(new TransactionFilter { Skip = 2, Take = 2 });
        Assert.Equal([4L, 3], page.Select(i => i.AmountCents));
        Assert.Equal(6, await _t.Transactions.CountAsync(new TransactionFilter { Skip = 2, Take = 2 }));
    }

    [Fact]
    public async Task Filters_by_period_account_category_and_kind()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();
        var fun = await _t.Expense("Unterhaltung");
        var salary = await _t.Income();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 2, 28), 1, giro, food));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 1), 2, giro, fun));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 31), 3, cash, food));
        await _t.Transactions.CreateAsync(TransactionInput.Income(new DateOnly(2026, 4, 1), 4, giro, salary));
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(new DateOnly(2026, 3, 15), 5, giro, cash));

        async Task<long[]> Amounts(TransactionFilter f) =>
            (await _t.Transactions.QueryAsync(f)).Select(i => i.AmountCents).Order().ToArray();

        Assert.Equal(new long[] { 2, 3, 5 }, await Amounts(new TransactionFilter { Period = Period.Month(2026, 3) }));
        Assert.Equal(new long[] { 3, 5 }, await Amounts(new TransactionFilter { AccountId = cash })); // incoming transfer included
        Assert.Equal(new long[] { 1, 3 }, await Amounts(new TransactionFilter { CategoryId = food }));
        Assert.Equal(new long[] { 4 }, await Amounts(new TransactionFilter { Kind = TransactionKind.Income }));
        Assert.Equal(new long[] { 2 }, await Amounts(new TransactionFilter { Period = Period.Month(2026, 3), AccountId = giro, Kind = TransactionKind.Expense }));
    }

    [Fact]
    public async Task Search_matches_note_payee_tag_and_exact_amount()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 1345, giro, food) with { Note = "Wocheneinkauf" });
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 300, giro, food) with { Payee = "Bäckerei Muster" });
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 615, giro, food) with { Tags = ["Kiosk"] });
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 1250, giro, food) with { Note = "50% Rabatt" });

        async Task<long[]> Find(string s) =>
            (await _t.Transactions.QueryAsync(new TransactionFilter { Search = s })).Select(i => i.AmountCents).Order().ToArray();

        Assert.Equal(new long[] { 1345 }, await Find("einkauf"));
        Assert.Equal(new long[] { 300 }, await Find("muster"));
        Assert.Equal(new long[] { 615 }, await Find("KIOSK"));
        Assert.Equal(new long[] { 1345 }, await Find("13,45"));
        Assert.Equal(new long[] { 1250 }, await Find("12,5"));
        Assert.Equal(new long[] { 1250 }, await Find("50%")); // LIKE wildcards are literal
        Assert.Empty(await Find("5_%"));
        Assert.Equal(1, await _t.Transactions.CountAsync(new TransactionFilter { Search = "Kiosk" }));
    }

    [Fact]
    public async Task Payee_suggestions_by_prefix_most_used_first()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        foreach (var payee in new[] { "Bistro", "Biomarkt", "Biomarkt", "Supermarkt" })
            await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food) with { Payee = payee });

        Assert.Equal(["Biomarkt", "Bistro"], await _t.Transactions.SuggestPayeesAsync("Bi"));
        Assert.Equal(["Biomarkt"], await _t.Transactions.SuggestPayeesAsync("Bi", max: 1));
    }

    [Fact]
    public async Task Timestamps_are_utc_from_the_clock()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        var item = await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food));
        _t.Clock.Now = _t.Clock.Now.AddHours(1);
        await _t.Transactions.UpdateAsync(item.Id, item.ToInput() with { AmountCents = 200 });

        await using var db = _t.Database.CreateContext();
        var row = db.Transactions.Single();
        Assert.Equal(new DateTime(2026, 10, 26, 12, 0, 0, DateTimeKind.Utc), row.CreatedAt);
        Assert.Equal(new DateTime(2026, 10, 26, 13, 0, 0, DateTimeKind.Utc), row.UpdatedAt);
    }
}
