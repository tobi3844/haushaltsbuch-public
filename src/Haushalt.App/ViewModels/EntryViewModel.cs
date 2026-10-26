using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>
/// Quick entry and full edit of one transaction.
/// New booking: type the amount, tap a category tile, done. The tile tap books immediately;
/// date (today), account (default account) and kind (expense) are preset. Mistakes are undone
/// from the snackbar. In edit mode a tile tap only selects and "Speichern" writes.
/// </summary>
public sealed partial class EntryViewModel : ViewModelBase, IQueryAttributable
{
    private readonly ITransactionService _transactions;
    private readonly ICategoryService _categories;
    private readonly IAccountService _accounts;
    private readonly INavigationService _navigation;
    private readonly TimeProvider _clock;

    private IReadOnlyList<Account> _accountList = [];
    private long? _defaultAccountId;
    private readonly Dictionary<CategoryKind, IReadOnlyList<Category>> _choices = [];
    private long? _undoId;
    private CancellationTokenSource? _snackbarTimer;
    private CancellationTokenSource? _payeeLookup;

    // Edit mode: id passed by navigation, the loaded booking and the current tile selection.
    private long? _pendingEditId;
    private TransactionItem? _original;
    private long? _selectedTileId;

    public EntryViewModel(
        AppInitializer init, IDialogService dialogs, ITransactionService transactions, ICategoryService categories,
        IAccountService accounts, INavigationService navigation, TimeProvider clock)
        : base(init, dialogs)
    {
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;
        _navigation = navigation;
        _clock = clock;
        BookedOn = clock.Today();
    }

    /// <summary>Raised when the view should put the cursor (and keyboard) on the amount field.</summary>
    public event EventHandler? FocusAmountRequested;

    public ObservableCollection<EntryTile> Tiles { get; } = [];
    public ObservableCollection<string> PayeeSuggestions { get; } = [];

    public bool IsEditMode => _original is not null || _pendingEditId is not null;
    public bool IsNewMode => !IsEditMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpense), nameof(IsIncome), nameof(IsTransfer), nameof(TileHeader))]
    public partial TransactionKind Kind { get; set; } = TransactionKind.Expense;

    public bool IsExpense => Kind == TransactionKind.Expense;
    public bool IsIncome => Kind == TransactionKind.Income;
    public bool IsTransfer => Kind == TransactionKind.Transfer;

    public string TileHeader => (Kind, IsEditMode) switch
    {
        (TransactionKind.Transfer, true) => "Auf Konto",
        (TransactionKind.Transfer, false) => "Auf Konto – Antippen bucht",
        (_, true) => "Kategorie",
        _ => "Kategorie – Antippen bucht",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AmountError), nameof(HasAmountError))]
    public partial string AmountText { get; set; } = "";

    /// <summary>Set after a booking attempt without amount; cleared on the next keystroke.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AmountError), nameof(HasAmountError))]
    public partial bool AmountRequired { get; set; }

    public string? AmountError =>
        AmountText.Length > 0 && !Money.TryParse(AmountText, out _) ? "Ungültiger Betrag (höchstens 2 Nachkommastellen)"
        : AmountRequired ? "Bitte zuerst einen Betrag eingeben"
        : null;

    public bool HasAmountError => AmountError is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DateLabel))]
    public partial DateOnly BookedOn { get; set; }

    public string DateLabel
    {
        get
        {
            var today = _clock.Today();
            return BookedOn == today ? "Heute"
                : BookedOn == today.AddDays(-1) ? "Gestern"
                : BookedOn.ToString("ddd, dd.MM.yy");
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccountLabel))]
    public partial Account? Account { get; set; }

    public string AccountLabel => Account?.Name ?? "Kein Konto";

    [ObservableProperty]
    public partial bool ShowDetails { get; set; }

    [ObservableProperty]
    public partial string Payee { get; set; } = "";

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    [ObservableProperty]
    public partial string TagsText { get; set; } = "";

    [ObservableProperty]
    public partial bool HasPayeeSuggestions { get; set; }

    [ObservableProperty]
    public partial bool HasNoAccount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSnackbar))]
    public partial string? SnackbarText { get; set; }

    public bool HasSnackbar => SnackbarText is not null;

    [ObservableProperty]
    public partial bool SnackbarCanUndo { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && value is long id)
        {
            _pendingEditId = id;
            MarkStale();
            OnPropertyChanged(nameof(IsEditMode));
            OnPropertyChanged(nameof(IsNewMode));
            OnPropertyChanged(nameof(TileHeader));
        }
    }

    partial void OnAmountTextChanged(string value) => AmountRequired = false;

    // RunAsync shows any failure; LookupPayeesAsync itself only absorbs its own cancellation.
    partial void OnPayeeChanged(string value) => _ = RunAsync(() => LookupPayeesAsync(value));

    protected override async Task LoadAsync()
    {
        _choices.Clear();
        _accountList = await _accounts.ListAsync();
        _defaultAccountId = await _accounts.GetDefaultAccountIdAsync();
        HasNoAccount = _accountList.Count == 0;

        if (_pendingEditId is { } editId)
        {
            await LoadForEditAsync(editId);
            return;
        }

        // Fresh snapshot (names may have changed, a restore may have replaced everything).
        Account = _accountList.FirstOrDefault(a => a.Id == Account?.Id) ?? DefaultAccount();
        await RebuildTilesAsync();
        RequestAmountFocus();
    }

    protected override Task OnReappearingAsync()
    {
        // Back on the tab after a while: "today" may have moved on.
        if (IsNewMode && AmountText.Length == 0)
            BookedOn = _clock.Today();
        RequestAmountFocus();
        return Task.CompletedTask;
    }

    private async Task LoadForEditAsync(long id)
    {
        var item = await _transactions.GetAsync(id);
        _original = item;

        // Archived accounts stay valid for an existing booking (core-api section 4).
        if (_accountList.All(a => a.Id != item.AccountId))
            _accountList = [.. _accountList, await _accounts.GetAsync(item.AccountId)];
        if (item.CounterAccountId is { } counter && _accountList.All(a => a.Id != counter))
            _accountList = [.. _accountList, await _accounts.GetAsync(counter)];

        Kind = item.Kind;
        AmountText = Money.FromCents(item.AmountCents).ToString("0.00");
        BookedOn = item.BookedOn;
        Account = _accountList.First(a => a.Id == item.AccountId);
        Payee = item.Payee ?? "";
        Note = item.Note ?? "";
        TagsText = string.Join(", ", item.Tags);
        ShowDetails = true;
        _selectedTileId = item.Kind == TransactionKind.Transfer ? item.CounterAccountId : item.CategoryId;
        await RebuildTilesAsync();
    }

    private Account? DefaultAccount() =>
        _accountList.FirstOrDefault(a => a.Id == _defaultAccountId) ?? _accountList.FirstOrDefault();

    private void RequestAmountFocus()
    {
        if (IsNewMode)
            FocusAmountRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task RebuildTilesAsync()
    {
        IEnumerable<EntryTile> tiles;
        if (Kind == TransactionKind.Transfer)
        {
            tiles = _accountList
                .Where(a => a.Id != Account?.Id && (!a.IsArchived || a.Id == _selectedTileId))
                .Select(a => new EntryTile(a.Id, a.Name, null));
        }
        else
        {
            var kind = Kind == TransactionKind.Income ? CategoryKind.Income : CategoryKind.Expense;
            if (!_choices.TryGetValue(kind, out var list))
            {
                // Ordered by recent use, so the most likely tiles sit at the top (briefing, phase 1).
                list = (await _categories.GetChoicesForEntryAsync(kind)).Select(c => c.Category).ToList();
                _choices[kind] = list;
            }

            // The edited booking may use an archived category; keep it selectable.
            if (_selectedTileId is { } selected && _original?.CategoryId == selected && list.All(c => c.Id != selected))
                list = [.. list, await _categories.GetAsync(selected)];
            tiles = list.Where(c => c.Kind == kind).Select(c => new EntryTile(c.Id, c.Name, c.Color));
        }

        Tiles.Clear();
        foreach (var tile in tiles)
        {
            tile.IsSelected = tile.Id == _selectedTileId;
            Tiles.Add(tile);
        }
    }

    [RelayCommand]
    private async Task SetKindAsync(TransactionKind kind)
    {
        if (Kind == kind)
            return;
        Kind = kind;
        _selectedTileId = _original is not null && _original.Kind == kind
            ? (kind == TransactionKind.Transfer ? _original.CounterAccountId : _original.CategoryId)
            : null;
        await RunAsync(RebuildTilesAsync);
        RequestAmountFocus();
    }

    [RelayCommand]
    private async Task ChooseAccountAsync()
    {
        var candidates = _accountList.Where(a => !a.IsArchived || a.Id == Account?.Id).ToList();
        if (candidates.Count == 0)
            return;
        var name = await Dialogs.ChooseAsync(IsTransfer ? "Von Konto" : "Konto", candidates.Select(a => a.Name).ToList());
        var chosen = candidates.FirstOrDefault(a => a.Name == name);
        if (chosen is not null && chosen.Id != Account?.Id)
        {
            Account = chosen;
            if (IsTransfer)
            {
                if (_selectedTileId == chosen.Id)
                    _selectedTileId = null;
                await RunAsync(RebuildTilesAsync);
            }
        }

        RequestAmountFocus();
    }

    [RelayCommand]
    private void ToggleDetails() => ShowDetails = !ShowDetails;

    [RelayCommand]
    private void PickPayee(string payee)
    {
        Payee = payee;
        _payeeLookup?.Cancel();
        PayeeSuggestions.Clear();
        HasPayeeSuggestions = false;
    }

    [RelayCommand]
    private async Task TileTappedAsync(EntryTile tile)
    {
        if (IsEditMode)
        {
            _selectedTileId = tile.Id;
            foreach (var t in Tiles)
                t.IsSelected = t.Id == tile.Id;
            return;
        }

        await BookAsync(tile.Id);
    }

    private async Task BookAsync(long tileId)
    {
        if (!TryGetAmount(out var cents))
            return;
        if (Account is null)
        {
            await Dialogs.AlertAsync("Kein Konto", "Bitte zuerst unter „Mehr → Konten“ ein Konto anlegen.");
            return;
        }

        var input = BuildInput(cents, tileId);
        TransactionItem? booked = null;
        IsBusy = true;
        try
        {
            if (!await RunAsync(async () => booked = await _transactions.CreateAsync(input)))
                return;
        }
        finally
        {
            IsBusy = false;
        }

        ShowSnackbar("Gebucht: " + Describe(booked!), booked!.Id);
        ResetForNextEntry();
        NotifyDataChanged();
        // Usage order of the tiles changed; refresh quietly for the next entry.
        _choices.Clear();
        await RunAsync(RebuildTilesAsync);
        RequestAmountFocus();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_original is null || !TryGetAmount(out var cents))
            return;
        if (_selectedTileId is not { } tileId)
        {
            await Dialogs.AlertAsync("Unvollständig", IsTransfer ? "Bitte ein Zielkonto wählen." : "Bitte eine Kategorie wählen.");
            return;
        }

        var input = BuildInput(cents, tileId);
        if (await RunAsync(() => _transactions.UpdateAsync(_original.Id, input)))
        {
            NotifyDataChanged();
            await _navigation.GoBackAsync();
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_original is null)
            return;
        if (!await Dialogs.ConfirmAsync("Buchung löschen?", Describe(_original), "Löschen"))
            return;
        if (await RunAsync(() => _transactions.DeleteAsync(_original.Id)))
        {
            NotifyDataChanged();
            await _navigation.GoBackAsync();
        }
    }

    [RelayCommand]
    private async Task UndoAsync()
    {
        if (_undoId is not { } id)
            return;
        _undoId = null;
        if (await RunAsync(() => _transactions.DeleteAsync(id)))
        {
            ShowSnackbar("Buchung rückgängig gemacht", null);
            NotifyDataChanged();
            _choices.Clear();
            await RunAsync(RebuildTilesAsync);
        }

        RequestAmountFocus();
    }

    private bool TryGetAmount(out long cents)
    {
        if (Money.TryParse(AmountText, out cents) && cents > 0)
            return true;
        AmountRequired = true;
        FocusAmountRequested?.Invoke(this, EventArgs.Empty);
        return false;
    }

    private TransactionInput BuildInput(long cents, long tileId)
    {
        var tags = TagsText.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new TransactionInput(
            Kind,
            BookedOn,
            cents,
            Account!.Id,
            CounterAccountId: Kind == TransactionKind.Transfer ? tileId : null,
            CategoryId: Kind == TransactionKind.Transfer ? null : tileId,
            Payee: Payee,
            Note: Note,
            Tags: tags);
    }

    private static string Describe(TransactionItem item) =>
        item.Kind == TransactionKind.Transfer
            ? $"{Money.Format(item.AmountCents)} · {item.AccountName} → {item.CounterAccountName}"
            : $"{Money.Format(item.SignedCents)} · {item.CategoryName}";

    private void ResetForNextEntry()
    {
        AmountText = "";
        AmountRequired = false;
        Payee = "";
        Note = "";
        TagsText = "";
        ShowDetails = false;
        BookedOn = _clock.Today();
        Account = DefaultAccount();
        Kind = TransactionKind.Expense;
        _selectedTileId = null;
    }

    private void ShowSnackbar(string text, long? undoId)
    {
        _undoId = undoId;
        SnackbarText = text;
        SnackbarCanUndo = undoId is not null;

        _snackbarTimer?.Cancel();
        var cts = _snackbarTimer = new CancellationTokenSource();
        _ = HideSnackbarLaterAsync(cts.Token);
    }

    private async Task HideSnackbarLaterAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(6), ct);
            SnackbarText = null;
            SnackbarCanUndo = false;
            _undoId = null;
        }
        catch (OperationCanceledException)
        {
            // A newer snackbar replaced this one.
        }
    }

    private async Task LookupPayeesAsync(string prefix)
    {
        _payeeLookup?.Cancel();
        var cts = _payeeLookup = new CancellationTokenSource();
        try
        {
            IReadOnlyList<string> found = [];
            if (prefix.Length >= 2)
            {
                await Task.Delay(200, cts.Token);
                found = await _transactions.SuggestPayeesAsync(prefix, 5, cts.Token);
            }

            cts.Token.ThrowIfCancellationRequested();
            PayeeSuggestions.Clear();
            foreach (var p in found.Where(p => !string.Equals(p, prefix, StringComparison.Ordinal)))
                PayeeSuggestions.Add(p);
            HasPayeeSuggestions = PayeeSuggestions.Count > 0;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer keystroke.
        }
    }
}
