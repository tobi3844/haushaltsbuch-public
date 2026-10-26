using Haushalt.Core;

namespace Haushalt.Core.Tests;

public class TransactionValidatorTests
{
    private static Transaction Expense(long amount = 100) =>
        new() { Kind = TransactionKind.Expense, AmountCents = amount, AccountId = 1, CategoryId = 10 };

    private static Transaction Transfer(long? counter = 2) =>
        new() { Kind = TransactionKind.Transfer, AmountCents = 100, AccountId = 1, CounterAccountId = counter };

    [Fact]
    public void Valid_expense_has_no_errors() =>
        Assert.Empty(TransactionValidator.Validate(Expense(), CategoryKind.Expense));

    // Invariant 1: amount_cents > 0
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-500)]
    public void Invariant1_amount_must_be_positive(long amount) =>
        Assert.Single(TransactionValidator.Validate(Expense(amount), CategoryKind.Expense));

    [Fact]
    public void Invariant1_applies_to_transfers_too()
    {
        var t = Transfer();
        t.AmountCents = 0;
        Assert.Single(TransactionValidator.Validate(t, null));
    }

    // Invariant 2: transfer => counter account set, no category, counter != account
    [Fact]
    public void Invariant2_valid_transfer_has_no_errors() =>
        Assert.Empty(TransactionValidator.Validate(Transfer(), null));

    [Fact]
    public void Invariant2_transfer_requires_counter_account() =>
        Assert.Single(TransactionValidator.Validate(Transfer(counter: null), null));

    [Fact]
    public void Invariant2_transfer_must_not_target_same_account() =>
        Assert.Single(TransactionValidator.Validate(Transfer(counter: 1), null));

    [Fact]
    public void Invariant2_transfer_must_not_have_category()
    {
        var t = Transfer();
        t.CategoryId = 10;
        Assert.Single(TransactionValidator.Validate(t, CategoryKind.Expense));
    }

    // Invariant 3: expense/income => no counter account
    [Theory]
    [InlineData(TransactionKind.Expense, CategoryKind.Expense)]
    [InlineData(TransactionKind.Income, CategoryKind.Income)]
    public void Invariant3_expense_and_income_must_not_have_counter_account(TransactionKind kind, CategoryKind categoryKind)
    {
        var t = new Transaction { Kind = kind, AmountCents = 100, AccountId = 1, CounterAccountId = 2, CategoryId = 10 };
        Assert.Single(TransactionValidator.Validate(t, categoryKind));
    }

    // Invariant 4: category kind matches transaction kind
    [Theory]
    [InlineData(TransactionKind.Expense, CategoryKind.Income)]
    [InlineData(TransactionKind.Income, CategoryKind.Expense)]
    public void Invariant4_category_kind_must_match(TransactionKind kind, CategoryKind categoryKind)
    {
        var t = new Transaction { Kind = kind, AmountCents = 100, AccountId = 1, CategoryId = 10 };
        Assert.Single(TransactionValidator.Validate(t, categoryKind));
    }

    [Theory]
    [InlineData(TransactionKind.Expense, CategoryKind.Expense)]
    [InlineData(TransactionKind.Income, CategoryKind.Income)]
    public void Invariant4_matching_category_kind_is_valid(TransactionKind kind, CategoryKind categoryKind)
    {
        var t = new Transaction { Kind = kind, AmountCents = 100, AccountId = 1, CategoryId = 10 };
        Assert.Empty(TransactionValidator.Validate(t, categoryKind));
    }
}
