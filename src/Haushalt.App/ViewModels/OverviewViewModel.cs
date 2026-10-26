using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Month overview: income/expense of the month, top categories as bars, balance per account.</summary>
public sealed partial class OverviewViewModel : ViewModelBase
{
    private static readonly Color PositiveColor = Color.FromArgb("#1E8449");
    private static readonly Color NegativeColor = Color.FromArgb("#B03A2E");

    private readonly IReportService _reports;
    private readonly ICategoryService _categories;
    private readonly IBackupService _backups;
    private readonly INavigationService _navigation;
    private readonly TimeProvider _clock;

    public OverviewViewModel(
        AppInitializer init, IDialogService dialogs, IReportService reports, ICategoryService categories,
        IBackupService backups, INavigationService navigation, TimeProvider clock)
        : base(init, dialogs)
    {
        _reports = reports;
        _categories = categories;
        _backups = backups;
        _navigation = navigation;
        _clock = clock;
        Month = Period.MonthOf(clock.Today());
    }

    public ObservableCollection<CategoryBar> ExpenseBars { get; } = [];
    public ObservableCollection<CategoryBar> IncomeBars { get; } = [];
    public ObservableCollection<BalanceRow> Balances { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthTitle), nameof(BalanceTitle))]
    public partial Period Month { get; set; }

    public string MonthTitle => Month.From.ToString("MMMM yyyy");
    public string BalanceTitle => Month.To >= _clock.Today() ? "Kontostände" : $"Kontostände am {Month.To:dd.MM.yyyy}";

    [ObservableProperty]
    public partial string IncomeText { get; set; } = "";

    [ObservableProperty]
    public partial string ExpenseText { get; set; } = "";

    [ObservableProperty]
    public partial string NetText { get; set; } = "";

    [ObservableProperty]
    public partial Color NetColor { get; set; } = PositiveColor;

    [ObservableProperty]
    public partial string TotalBalanceText { get; set; } = "";

    [ObservableProperty]
    public partial Color TotalBalanceColor { get; set; } = PositiveColor;

    [ObservableProperty]
    public partial bool HasNoExpenses { get; set; }

    [ObservableProperty]
    public partial bool HasIncomes { get; set; }

    [ObservableProperty]
    public partial bool ExportRecommended { get; set; }

    [ObservableProperty]
    public partial string ExportHint { get; set; } = "";

    protected override async Task LoadAsync()
    {
        var month = Month;
        var summary = await _reports.GetSummaryAsync(month);
        // Balances at the end of the shown month; for the running month this includes everything booked so far
        // and anything already entered for later days of the month.
        // Archived accounts count towards the total; a non-zero rest is listed so the total stays explainable.
        var balances = (await _reports.GetBalancesAsync(asOf: month.To, includeArchived: true))
            .Where(b => !b.IsArchived || b.BalanceCents != 0)
            .ToList();
        if (month != Month)
            return;   // user flipped months meanwhile

        IncomeText = Money.Format(summary.IncomeCents);
        ExpenseText = Money.Format(summary.ExpenseCents);
        NetText = Money.Format(summary.NetCents);
        NetColor = summary.NetCents >= 0 ? PositiveColor : NegativeColor;

        Fill(ExpenseBars, summary.Expenses, summary.ExpenseCents);
        Fill(IncomeBars, summary.Incomes, summary.IncomeCents);
        HasNoExpenses = ExpenseBars.Count == 0;
        HasIncomes = IncomeBars.Count > 0;

        Balances.Clear();
        foreach (var b in balances)
            Balances.Add(new BalanceRow(b.IsArchived ? b.Name + " (archiviert)" : b.Name, Money.Format(b.BalanceCents), b.BalanceCents < 0));
        var total = balances.Sum(b => b.BalanceCents);
        TotalBalanceText = Money.Format(total);
        TotalBalanceColor = total >= 0 ? PositiveColor : NegativeColor;

        var status = await _backups.GetStatusAsync();
        ExportRecommended = status.ExportRecommended;
        ExportHint = status.LastExportUtc is { } last
            ? $"Letzte Sicherung außerhalb des Geräts: {last.ToLocalTime():dd.MM.yyyy}. Jetzt exportieren?"
            : "Noch keine Sicherung außerhalb des Geräts. Jetzt exportieren?";
    }

    private static void Fill(ObservableCollection<CategoryBar> target, IReadOnlyList<CategoryTotal> totals, long sum)
    {
        target.Clear();
        var max = totals.Count > 0 ? totals.Max(t => t.AmountCents) : 0;
        foreach (var t in totals)
        {
            target.Add(new CategoryBar(
                t.CategoryId,
                t.Name,
                Money.Format(t.AmountCents),
                max > 0 ? (double)t.AmountCents / max : 0,   // bar length only, never used for money
                sum > 0 ? $"{Math.Round(100m * t.AmountCents / sum, MidpointRounding.AwayFromZero)} %" : "",
                Palette.ColorFor(t.CategoryId, t.Color)));
        }
    }

    [RelayCommand]
    private Task PreviousMonthAsync()
    {
        Month = Month.PreviousMonth();
        return RunAsync(LoadAsync);
    }

    [RelayCommand]
    private Task NextMonthAsync()
    {
        Month = Month.NextMonth();
        return RunAsync(LoadAsync);
    }

    [RelayCommand]
    private Task CurrentMonthAsync()
    {
        Month = Period.MonthOf(_clock.Today());
        return RunAsync(LoadAsync);
    }

    [RelayCommand]
    private async Task ShowCategoryAsync(CategoryBar bar)
    {
        var parameters = new Dictionary<string, object> { ["period"] = Month };
        if (bar.CategoryId != 0)
        {
            Category? category = null;
            if (!await RunAsync(async () => category = await _categories.GetAsync(bar.CategoryId)))
                return;
            parameters["category"] = category!;
        }

        await _navigation.GoToAsync("//" + Routes.Transactions, parameters);
    }

    [RelayCommand]
    private Task ShowMonthAsync() =>
        _navigation.GoToAsync("//" + Routes.Transactions, new Dictionary<string, object> { ["period"] = Month });

    [RelayCommand]
    private Task OpenBackupAsync() => _navigation.GoToAsync(Routes.Backup);
}

/// <param name="Fraction">Bar length relative to the largest category, 0..1. Display only.</param>
public sealed record CategoryBar(long CategoryId, string Name, string AmountText, double Fraction, string ShareText, Color Color);

public sealed record BalanceRow(string Name, string AmountText, bool IsNegative);
