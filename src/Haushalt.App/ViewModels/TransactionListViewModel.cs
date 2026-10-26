using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Booking list grouped by month with search, filters, paging and swipe actions.</summary>
public sealed partial class TransactionListViewModel : ViewModelBase, IQueryAttributable
{
    private const int PageSize = 100;

    private readonly ITransactionService _transactions;
    private readonly IAccountService _accounts;
    private readonly ICategoryService _categories;
    private readonly INavigationService _navigation;
    private readonly TimeProvider _clock;

    private int _loaded;
    private bool _hasMore;
    private int _generation;
    private CancellationTokenSource? _searchDelay;
    private CancellationTokenSource? _snackbarTimer;
    private long? _undoId;

    public TransactionListViewModel(
        AppInitializer init, IDialogService dialogs, ITransactionService transactions, IAccountService accounts,
        ICategoryService categories, INavigationService navigation, TimeProvider clock)
        : base(init, dialogs)
    {
        _transactions = transactions;
        _accounts = accounts;
        _categories = categories;
        _navigation = navigation;
        _clock = clock;
    }

    public ObservableCollection<TransactionGroup> Groups { get; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccountFilterLabel), nameof(IsAccountFiltered))]
    public partial Account? AccountFilter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CategoryFilterLabel), nameof(IsCategoryFiltered))]
    public partial Category? CategoryFilter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeriodFilterLabel), nameof(IsPeriodFiltered))]
    public partial Period? PeriodFilter { get; set; }

    public string AccountFilterLabel => AccountFilter?.Name ?? "Alle Konten";
    public string CategoryFilterLabel => CategoryFilter?.Name ?? "Alle Kategorien";
    public string PeriodFilterLabel => PeriodFilter is { } p ? Describe(p) : "Gesamter Zeitraum";
    public bool IsAccountFiltered => AccountFilter is not null;
    public bool IsCategoryFiltered => CategoryFilter is not null;
    public bool IsPeriodFiltered => PeriodFilter is not null;

    [ObservableProperty]
    public partial string CountText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSnackbar))]
    public partial string? SnackbarText { get; set; }

    public bool HasSnackbar => SnackbarText is not null;

    /// <summary>Opened from the overview with a preset period and optional category.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("period", out var period))
            return;
        PeriodFilter = period as Period?;
        AccountFilter = null;
        CategoryFilter = query.TryGetValue("category", out var category) ? category as Category : null;
        SearchText = "";
        query.Clear();
        MarkStale();
    }

    partial void OnSearchTextChanged(string value) => _ = ReloadAfterTypingAsync();

    protected override Task LoadAsync() => ReloadAsync();

    private TransactionFilter Filter() => new()
    {
        Period = PeriodFilter,
        AccountId = AccountFilter?.Id,
        CategoryId = CategoryFilter?.Id,
        Search = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
    };

    private async Task ReloadAsync()
    {
        var generation = ++_generation;
        var filter = Filter();
        var count = await _transactions.CountAsync(filter);
        var items = await _transactions.QueryAsync(filter with { Take = PageSize });
        if (generation != _generation)
            return;   // a newer reload started meanwhile

        Groups.Clear();
        _loaded = 0;
        Append(items);
        _hasMore = _loaded < count;
        CountText = count == 1 ? "1 Buchung" : $"{count:N0} Buchungen";
        IsEmpty = count == 0;
    }

    private void Append(IReadOnlyList<TransactionItem> items)
    {
        var accountId = AccountFilter?.Id;
        foreach (var month in items.GroupBy(i => (i.BookedOn.Year, i.BookedOn.Month)))
        {
            var rows = month.Select(i => new TransactionRowViewModel(i, accountId));
            var last = Groups.LastOrDefault();
            if (last is not null && last.Year == month.Key.Year && last.Month == month.Key.Month)
            {
                foreach (var row in rows)
                    last.Add(row);
            }
            else
            {
                Groups.Add(new TransactionGroup(month.Key.Year, month.Key.Month, rows));
            }
        }

        _loaded += items.Count;
    }

    private async Task ReloadAfterTypingAsync()
    {
        _searchDelay?.Cancel();
        var cts = _searchDelay = new CancellationTokenSource();
        try
        {
            await Task.Delay(300, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await RunAsync(ReloadAsync);
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (!_hasMore || IsBusy)
            return;
        IsBusy = true;
        try
        {
            var generation = _generation;
            await RunAsync(async () =>
            {
                var items = await _transactions.QueryAsync(Filter() with { Skip = _loaded, Take = PageSize });
                if (generation != _generation)
                    return;
                Append(items);
                _hasMore = items.Count == PageSize;
            });
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ChooseAccountFilterAsync()
    {
        IReadOnlyList<Account> accounts = [];
        if (!await RunAsync(async () => accounts = await _accounts.ListAsync(includeArchived: true)))
            return;
        var options = new List<string> { "Alle Konten" };
        options.AddRange(accounts.Select(a => a.IsArchived ? a.Name + " (archiviert)" : a.Name));
        var choice = await Dialogs.ChooseAsync("Konto", options);
        if (choice is null)
            return;
        var index = options.IndexOf(choice);
        AccountFilter = index <= 0 ? null : accounts[index - 1];
        await RunAsync(ReloadAsync);
    }

    [RelayCommand]
    private async Task ChooseCategoryFilterAsync()
    {
        IReadOnlyList<Category> categories = [];
        if (!await RunAsync(async () => categories = await _categories.ListAsync(includeArchived: true)))
            return;
        var ordered = categories.OrderBy(c => c.Kind).ThenBy(c => c.SortOrder).ThenBy(c => c.Name).ToList();
        var options = new List<string> { "Alle Kategorien" };
        options.AddRange(ordered.Select(c => (c.Kind == CategoryKind.Income ? "Einnahme: " : "Ausgabe: ") + c.Name));
        var choice = await Dialogs.ChooseAsync("Kategorie", options);
        if (choice is null)
            return;
        var index = options.IndexOf(choice);
        CategoryFilter = index <= 0 ? null : ordered[index - 1];
        await RunAsync(ReloadAsync);
    }

    [RelayCommand]
    private async Task ChoosePeriodFilterAsync()
    {
        var today = _clock.Today();
        var thisMonth = Period.MonthOf(today);
        var choices = new List<(string Label, Period? Period)>
        {
            ("Gesamter Zeitraum", null),
            ("Dieser Monat", thisMonth),
            ("Letzter Monat", thisMonth.PreviousMonth()),
            ("Dieses Jahr", Period.Year(today.Year)),
            ("Letztes Jahr", Period.Year(today.Year - 1)),
        };
        var choice = await Dialogs.ChooseAsync("Zeitraum", choices.Select(c => c.Label).ToList());
        if (choice is null)
            return;
        PeriodFilter = choices.First(c => c.Label == choice).Period;
        await RunAsync(ReloadAsync);
    }

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        AccountFilter = null;
        CategoryFilter = null;
        PeriodFilter = null;
        SearchText = "";
        await RunAsync(ReloadAsync);
    }

    [RelayCommand]
    private Task EditAsync(TransactionRowViewModel row) =>
        _navigation.GoToAsync(Routes.EditTransaction, new Dictionary<string, object> { ["id"] = row.Id });

    [RelayCommand]
    private async Task DeleteAsync(TransactionRowViewModel row)
    {
        if (!await RunAsync(() => _transactions.DeleteAsync(row.Id)))
            return;
        NotifyDataChanged();
        await RunAsync(ReloadAsync);
        _undoId = row.Id;
        ShowSnackbar($"Gelöscht: {row.AmountText} · {row.Title}");
    }

    [RelayCommand]
    private async Task UndoDeleteAsync()
    {
        if (_undoId is not { } id)
            return;
        _undoId = null;
        SnackbarText = null;
        if (await RunAsync(() => _transactions.UndeleteAsync(id)))
        {
            NotifyDataChanged();
            await RunAsync(ReloadAsync);
        }
    }

    private void ShowSnackbar(string text)
    {
        SnackbarText = text;
        _snackbarTimer?.Cancel();
        var cts = _snackbarTimer = new CancellationTokenSource();
        _ = HideLaterAsync(cts.Token);

        async Task HideLaterAsync(CancellationToken ct)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(6), ct);
                SnackbarText = null;
                _undoId = null;
            }
            catch (OperationCanceledException)
            {
                // Replaced by a newer snackbar.
            }
        }
    }

    internal static string Describe(Period p)
    {
        if (p.From.Day == 1 && p.To == p.From.AddMonths(1).AddDays(-1))
            return p.From.ToString("MMMM yyyy");
        if (p.From.Month == 1 && p.From.Day == 1 && p.To == new DateOnly(p.From.Year, 12, 31))
            return p.From.Year.ToString();
        return $"{p.From:dd.MM.yyyy} – {p.To:dd.MM.yyyy}";
    }
}
