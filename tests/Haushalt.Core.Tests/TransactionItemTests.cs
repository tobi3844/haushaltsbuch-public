using Haushalt.Core;

namespace Haushalt.Core.Tests;

public class TransactionItemTests
{
    private static TransactionItem Item(TransactionKind kind, long account = 1, long? counter = null) =>
        new(1, new DateOnly(2026, 1, 1), kind, 500, account, "A", counter, counter is null ? null : "B",
            kind == TransactionKind.Transfer ? null : 7, null, null, null, null, null, []);

    [Fact]
    public void Signed_amount_from_account_view()
    {
        Assert.Equal(500, Item(TransactionKind.Income).SignedCentsFor(1));
        Assert.Equal(-500, Item(TransactionKind.Expense).SignedCentsFor(1));
        Assert.Equal(-500, Item(TransactionKind.Transfer, 1, 2).SignedCentsFor(1));
        Assert.Equal(500, Item(TransactionKind.Transfer, 1, 2).SignedCentsFor(2));
        Assert.Equal(0, Item(TransactionKind.Expense).SignedCentsFor(3));
    }

    [Fact]
    public void Signed_amount_without_account_ignores_transfers()
    {
        Assert.Equal(500, Item(TransactionKind.Income).SignedCents);
        Assert.Equal(-500, Item(TransactionKind.Expense).SignedCents);
        Assert.Equal(0, Item(TransactionKind.Transfer, 1, 2).SignedCents);
    }

    [Fact]
    public void Input_factories_satisfy_the_invariants()
    {
        var day = new DateOnly(2026, 1, 1);
        Assert.Empty(TransactionValidator.Validate(ToEntity(TransactionInput.Expense(day, 1, 1, 7)), CategoryKind.Expense));
        Assert.Empty(TransactionValidator.Validate(ToEntity(TransactionInput.Income(day, 1, 1, 8)), CategoryKind.Income));
        Assert.Empty(TransactionValidator.Validate(ToEntity(TransactionInput.Transfer(day, 1, 1, 2)), null));
    }

    private static Transaction ToEntity(TransactionInput i) => new()
    {
        Kind = i.Kind, BookedOn = i.BookedOn, AmountCents = i.AmountCents, AccountId = i.AccountId,
        CounterAccountId = i.CounterAccountId, CategoryId = i.CategoryId,
    };
}
