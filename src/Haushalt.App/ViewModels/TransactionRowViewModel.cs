using System.Collections.ObjectModel;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Display form of one booking in the list. Formatting lives here, not in the view.</summary>
public sealed class TransactionRowViewModel
{
    private static readonly Color IncomeColor = Color.FromArgb("#1E8449");
    private static readonly Color ExpenseColor = Color.FromArgb("#B03A2E");
    private static readonly Color NeutralColor = Color.FromArgb("#5D6D7E");

    public TransactionRowViewModel(TransactionItem item, long? accountFilter)
    {
        Item = item;
        DateText = item.BookedOn.ToString("ddd dd.MM.");

        var signed = accountFilter is { } accountId ? item.SignedCentsFor(accountId) : item.SignedCents;
        if (item.Kind == TransactionKind.Transfer)
        {
            Title = "Umbuchung";
            AccountText = $"{item.AccountName} → {item.CounterAccountName}";
            // Without an account view a transfer neither adds nor removes money: show it unsigned.
            AmountText = accountFilter is null ? Money.Format(item.AmountCents) : Money.Format(signed);
            AmountColor = NeutralColor;
            BadgeColor = NeutralColor;
            BadgeText = "⇄";
        }
        else
        {
            Title = item.CategoryName ?? "Ohne Kategorie";
            AccountText = item.AccountName;
            AmountText = Money.Format(signed);
            AmountColor = item.Kind == TransactionKind.Income ? IncomeColor : ExpenseColor;
            BadgeColor = Palette.ColorFor(item.CategoryId ?? 0, item.CategoryColor);
            BadgeText = Title.Length > 0 ? Title[..Math.Min(2, Title.Length)] : "?";
        }

        var details = new[] { item.Payee, item.Note }.Where(s => !string.IsNullOrWhiteSpace(s));
        DetailText = string.Join(" · ", details.Concat(item.Tags.Select(t => "#" + t)));
    }

    public TransactionItem Item { get; }
    public long Id => Item.Id;
    public string DateText { get; }
    public string Title { get; }
    public string AccountText { get; }
    public string DetailText { get; }
    public bool HasDetail => DetailText.Length > 0;
    public string AmountText { get; }
    public Color AmountColor { get; }
    public Color BadgeColor { get; }
    public string BadgeText { get; }
}

/// <summary>Bookings of one calendar month, newest first.</summary>
public sealed class TransactionGroup(int year, int month, IEnumerable<TransactionRowViewModel> rows)
    : ObservableCollection<TransactionRowViewModel>(rows)
{
    public int Year { get; } = year;
    public int Month { get; } = month;
    public string Title { get; } = new DateOnly(year, month, 1).ToString("MMMM yyyy");
}
