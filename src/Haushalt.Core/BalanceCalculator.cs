namespace Haushalt.Core;

/// <summary>
/// Invariant 5: balance = opening balance + income - expense + incoming transfers - outgoing transfers,
/// ignoring soft-deleted transactions.
/// </summary>
public static class BalanceCalculator
{
    public static long BalanceCents(Account account, IEnumerable<Transaction> transactions, DateOnly? until = null)
    {
        var balance = account.OpeningBalanceCents;
        foreach (var t in transactions)
        {
            if (t.IsDeleted || (until is { } u && t.BookedOn > u))
                continue;

            balance += t.Kind switch
            {
                TransactionKind.Income when t.AccountId == account.Id => t.AmountCents,
                TransactionKind.Expense when t.AccountId == account.Id => -t.AmountCents,
                TransactionKind.Transfer when t.AccountId == account.Id => -t.AmountCents,
                TransactionKind.Transfer when t.CounterAccountId == account.Id => t.AmountCents,
                _ => 0,
            };
        }

        return balance;
    }
}
