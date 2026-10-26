using Haushalt.Core;

namespace Haushalt.Data.Tests;

public class MasterDataTests : IDisposable
{
    private readonly TestDb _t = new();
    private static readonly DateOnly Day = new(2026, 10, 1);

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Account_names_are_trimmed_required_and_unique_ignoring_case()
    {
        var created = await _t.Accounts.CreateAsync(new AccountInput("  Bär  "));
        Assert.Equal("Bär", created.Name);
        Assert.Equal("EUR", created.Currency);

        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Accounts.CreateAsync(new AccountInput("BÄR")));
        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Accounts.CreateAsync(new AccountInput("  ")));

        var renamed = await _t.Accounts.UpdateAsync(created.Id, new AccountInput("bär", AccountType.Cash, -500));
        Assert.Equal("bär", renamed.Name);
        Assert.Equal(-500, renamed.OpeningBalanceCents);
    }

    [Fact]
    public async Task Accounts_are_appended_reordered_and_archived()
    {
        var a = await _t.Account("A");
        var b = await _t.Account("B");
        var c = await _t.Account("C");

        await _t.Accounts.ReorderAsync([c, a]);
        Assert.Equal([c, a, b], (await _t.Accounts.ListAsync()).Select(x => x.Id));

        await _t.Accounts.SetArchivedAsync(a, true);
        Assert.Equal([c, b], (await _t.Accounts.ListAsync()).Select(x => x.Id));
        Assert.Equal([c, a, b], (await _t.Accounts.ListAsync(includeArchived: true)).Select(x => x.Id));

        await Assert.ThrowsAsync<NotFoundException>(() => _t.Accounts.ReorderAsync([999]));
        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Accounts.ReorderAsync([a, a]));
    }

    [Fact]
    public async Task Account_with_transactions_cannot_be_deleted_even_if_they_are_soft_deleted()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var unused = await _t.Account("Leer");
        var tx = await _t.Transactions.CreateAsync(TransactionInput.Transfer(Day, 100, giro, cash));
        await _t.Transactions.DeleteAsync(tx.Id);

        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Accounts.DeleteAsync(cash));
        await _t.Accounts.DeleteAsync(unused);
        await Assert.ThrowsAsync<NotFoundException>(() => _t.Accounts.GetAsync(unused));
    }

    [Fact]
    public async Task Default_account_falls_back_to_first_active()
    {
        Assert.Null(await _t.Accounts.GetDefaultAccountIdAsync());
        var a = await _t.Account("A");
        var b = await _t.Account("B");
        Assert.Equal(a, await _t.Accounts.GetDefaultAccountIdAsync());

        await _t.Accounts.SetDefaultAccountAsync(b);
        Assert.Equal(b, await _t.Accounts.GetDefaultAccountIdAsync());

        await _t.Accounts.SetArchivedAsync(b, true);
        Assert.Equal(a, await _t.Accounts.GetDefaultAccountIdAsync());
        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Accounts.SetDefaultAccountAsync(b));
    }

    [Fact]
    public async Task Category_names_are_unique_per_kind_and_colors_validated()
    {
        await _t.Categories.CreateAsync(new CategoryInput("Sonstiges", CategoryKind.Expense));
        await _t.Categories.CreateAsync(new CategoryInput("Sonstiges", CategoryKind.Income));
        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Categories.CreateAsync(new CategoryInput("sonstiges", CategoryKind.Expense)));

        var colored = await _t.Categories.CreateAsync(new CategoryInput("Café", CategoryKind.Expense, "#a1b2c3", "coffee"));
        Assert.Equal("#A1B2C3", colored.Color);
        Assert.Equal("coffee", colored.Icon);
        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Categories.CreateAsync(new CategoryInput("Rot", CategoryKind.Expense, "red")));
    }

    [Fact]
    public async Task Invariant4_used_category_cannot_change_kind()
    {
        var giro = await _t.Account();
        var used = await _t.Expense("Benutzt");
        var unused = await _t.Expense("Frei");
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, used));

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            _t.Categories.UpdateAsync(used, new CategoryInput("Benutzt", CategoryKind.Income)));
        var moved = await _t.Categories.UpdateAsync(unused, new CategoryInput("Frei", CategoryKind.Income));
        Assert.Equal(CategoryKind.Income, moved.Kind);
    }

    [Fact]
    public async Task Categories_are_listed_and_reordered_per_kind()
    {
        var a = await _t.Expense("A");
        var b = await _t.Expense("B");
        var salary = await _t.Income();

        await _t.Categories.ReorderAsync(CategoryKind.Expense, [b, a]);
        Assert.Equal([b, a], (await _t.Categories.ListAsync(CategoryKind.Expense)).Select(c => c.Id));
        Assert.Equal([b, a, salary], (await _t.Categories.ListAsync()).Select(c => c.Id));
        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Categories.ReorderAsync(CategoryKind.Expense, [salary]));
    }

    [Fact]
    public async Task Used_category_cannot_be_deleted()
    {
        var giro = await _t.Account();
        var used = await _t.Expense("Benutzt");
        var unused = await _t.Expense("Frei");
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, used));

        await Assert.ThrowsAsync<ValidationFailedException>(() => _t.Categories.DeleteAsync(used));
        await _t.Categories.DeleteAsync(unused);
        Assert.Single(await _t.Categories.ListAsync());
    }

    [Fact]
    public async Task Entry_choices_put_recent_frequent_categories_first()
    {
        var giro = await _t.Account();
        var rare = await _t.Expense("Selten");
        var often = await _t.Expense("Oft");
        var old = await _t.Expense("Alt");
        var never = await _t.Expense("Nie");
        var archived = await _t.Expense("Archiviert");
        await _t.Categories.SetArchivedAsync(archived, true);

        var today = TestDb.Today;
        await _t.Transactions.CreateAsync(TransactionInput.Expense(today.AddDays(-1), 100, giro, rare));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(today.AddDays(-10), 100, giro, often));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(today.AddDays(-20), 100, giro, often));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(today.AddDays(-200), 100, giro, old));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(today.AddDays(-201), 100, giro, old));
        await _t.Transactions.CreateAsync(TransactionInput.Expense(today.AddDays(-202), 100, giro, old));

        var choices = await _t.Categories.GetChoicesForEntryAsync(CategoryKind.Expense);

        Assert.Equal([often, rare, old, never], choices.Select(c => c.Category.Id));
        Assert.Equal(2, choices[0].RecentUseCount);
        Assert.Equal(today.AddDays(-1), choices[1].LastUsedOn);
        Assert.Equal(0, choices[2].RecentUseCount);
        Assert.Equal(today.AddDays(-200), choices[2].LastUsedOn);
        Assert.Null(choices[3].LastUsedOn);
    }
}
