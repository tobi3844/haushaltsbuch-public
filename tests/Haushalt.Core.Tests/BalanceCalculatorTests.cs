using Haushalt.Core;

namespace Haushalt.Core.Tests;

// Invariant 5: balance = opening + income - expense + incoming transfers - outgoing transfers,
// without soft-deleted rows.
public class BalanceCalculatorTests
{
    private static readonly Account Giro = new() { Id = 1, Name = "Giro", OpeningBalanceCents = 10_000 };
    private static readonly DateOnly Day = new(2025, 1, 15);

    private static Transaction Tx(TransactionKind kind, long cents, long account = 1, long? counter = null, DateOnly? on = null) =>
        new() { Kind = kind, AmountCents = cents, AccountId = account, CounterAccountId = counter, BookedOn = on ?? Day };

    [Fact]
    public void Opening_balance_only() =>
        Assert.Equal(10_000, BalanceCalculator.BalanceCents(Giro, []));

    [Fact]
    public void Invariant5_combines_all_movements()
    {
        Transaction[] txs =
        [
            Tx(TransactionKind.Income, 250_00),
            Tx(TransactionKind.Expense, 45_38),
            Tx(TransactionKind.Transfer, 30_00, account: 1, counter: 2), // outgoing
            Tx(TransactionKind.Transfer, 12_50, account: 2, counter: 1), // incoming
        ];

        Assert.Equal(100_00 + 250_00 - 45_38 - 30_00 + 12_50, BalanceCalculator.BalanceCents(Giro, txs));
    }

    [Fact]
    public void Invariant5_ignores_soft_deleted_rows()
    {
        var deleted = Tx(TransactionKind.Expense, 99_99);
        deleted.DeletedAt = DateTime.UtcNow;

        Assert.Equal(10_000, BalanceCalculator.BalanceCents(Giro, [deleted]));
    }

    [Fact]
    public void Invariant5_ignores_other_accounts()
    {
        Transaction[] txs =
        [
            Tx(TransactionKind.Expense, 5_00, account: 2),
            Tx(TransactionKind.Income, 7_00, account: 3),
            Tx(TransactionKind.Transfer, 9_00, account: 2, counter: 3),
        ];

        Assert.Equal(10_000, BalanceCalculator.BalanceCents(Giro, txs));
    }

    [Fact]
    public void Balance_until_date_excludes_later_bookings()
    {
        Transaction[] txs =
        [
            Tx(TransactionKind.Expense, 1_00, on: new DateOnly(2024, 12, 31)),
            Tx(TransactionKind.Expense, 2_00, on: new DateOnly(2025, 1, 1)),
        ];

        Assert.Equal(10_000 - 1_00, BalanceCalculator.BalanceCents(Giro, txs, until: new DateOnly(2024, 12, 31)));
    }

    [Fact]
    public void Transfers_between_two_accounts_net_to_zero()
    {
        var savings = new Account { Id = 2, Name = "Sparbuch" };
        Transaction[] txs = [Tx(TransactionKind.Transfer, 123_45, account: 1, counter: 2)];

        var total = BalanceCalculator.BalanceCents(Giro, txs) + BalanceCalculator.BalanceCents(savings, txs);
        Assert.Equal(Giro.OpeningBalanceCents, total);
    }
}
