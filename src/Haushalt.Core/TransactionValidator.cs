namespace Haushalt.Core;

/// <summary>
/// Checks invariants 1-4 from docs/briefing.md section 3.
/// Returns human-readable (German) violations; an empty list means valid.
/// </summary>
public static class TransactionValidator
{
    /// <param name="categoryKind">Kind of the referenced category, or null if the transaction has none.</param>
    public static IReadOnlyList<string> Validate(Transaction transaction, CategoryKind? categoryKind)
    {
        var errors = new List<string>();

        // Invariant 1
        if (transaction.AmountCents <= 0)
            errors.Add($"Betrag muss größer 0 sein (ist {transaction.AmountCents} Cent).");

        if (transaction.Kind == TransactionKind.Transfer)
        {
            // Invariant 2
            if (transaction.CounterAccountId is null)
                errors.Add("Umbuchung ohne Gegenkonto.");
            else if (transaction.CounterAccountId == transaction.AccountId)
                errors.Add("Umbuchung mit identischem Konto und Gegenkonto.");
            if (transaction.CategoryId is not null || categoryKind is not null)
                errors.Add("Umbuchung darf keine Kategorie haben.");
        }
        else
        {
            // Invariant 3
            if (transaction.CounterAccountId is not null)
                errors.Add("Einnahme/Ausgabe darf kein Gegenkonto haben.");

            // Invariant 4
            var expected = transaction.Kind == TransactionKind.Expense ? CategoryKind.Expense : CategoryKind.Income;
            if (categoryKind is { } actual && actual != expected)
                errors.Add($"Kategorie-Art {actual} passt nicht zur Buchungsart {transaction.Kind}.");
        }

        return errors;
    }
}
