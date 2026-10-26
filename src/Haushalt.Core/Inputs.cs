namespace Haushalt.Core;

// Write models accepted by the services. See docs/core-api.md section 4.

public sealed record AccountInput(
    string Name,
    AccountType Type = AccountType.Other,
    long OpeningBalanceCents = 0);

public sealed record CategoryInput(
    string Name,
    CategoryKind Kind,
    string? Color = null,
    string? Icon = null);

public sealed record TransactionInput(
    TransactionKind Kind,
    DateOnly BookedOn,
    long AmountCents,
    long AccountId,
    long? CounterAccountId = null,
    long? CategoryId = null,
    string? Payee = null,
    string? Note = null,
    IReadOnlyList<string>? Tags = null)
{
    public static TransactionInput Expense(DateOnly bookedOn, long amountCents, long accountId, long categoryId) =>
        new(TransactionKind.Expense, bookedOn, amountCents, accountId, CategoryId: categoryId);

    public static TransactionInput Income(DateOnly bookedOn, long amountCents, long accountId, long categoryId) =>
        new(TransactionKind.Income, bookedOn, amountCents, accountId, CategoryId: categoryId);

    public static TransactionInput Transfer(DateOnly bookedOn, long amountCents, long fromAccountId, long toAccountId) =>
        new(TransactionKind.Transfer, bookedOn, amountCents, fromAccountId, CounterAccountId: toAccountId);
}
