using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Create or edit one account: name, type, opening balance, default flag, archive, delete.</summary>
public sealed partial class AccountEditViewModel(
    AppInitializer init, IDialogService dialogs, IAccountService accounts, INavigationService navigation)
    : ViewModelBase(init, dialogs), IQueryAttributable
{
    private long? _id;
    private bool _wasDefault;

    public IReadOnlyList<string> TypeLabels { get; } = AccountTypes.All.Select(AccountTypes.Label).ToList();

    public bool IsExisting => _id is not null;
    public string Title => IsExisting ? "Konto bearbeiten" : "Neues Konto";

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial int TypeIndex { get; set; } = AccountTypes.All.ToList().IndexOf(AccountType.Bank);

    /// <summary>Opening balance as typed; may be negative (e.g. a credit card).</summary>
    [ObservableProperty]
    public partial string OpeningBalanceText { get; set; } = "0,00";

    [ObservableProperty]
    public partial bool IsDefault { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveButtonText))]
    public partial bool IsArchived { get; set; }

    public string ArchiveButtonText => IsArchived ? "Wieder aktivieren" : "Archivieren";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = query.TryGetValue("id", out var id) && id is long value ? value : null;
        OnPropertyChanged(nameof(IsExisting));
        OnPropertyChanged(nameof(Title));
        MarkStale();
    }

    protected override async Task LoadAsync()
    {
        if (_id is not { } id)
            return;
        var account = await accounts.GetAsync(id);
        Name = account.Name;
        TypeIndex = AccountTypes.All.ToList().IndexOf(account.Type);
        OpeningBalanceText = Money.FromCents(account.OpeningBalanceCents).ToString("0.00");
        IsArchived = account.IsArchived;
        _wasDefault = IsDefault = await accounts.GetDefaultAccountIdAsync() == id;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        // An empty field means "no opening balance"; everything else must parse.
        long opening = 0;
        if (!string.IsNullOrWhiteSpace(OpeningBalanceText) && !TryParseSigned(OpeningBalanceText, out opening))
        {
            await Dialogs.AlertAsync("Anfangssaldo", "Bitte einen Betrag wie 1.234,56 oder -50 eingeben.");
            return;
        }

        var input = new AccountInput(Name, AccountTypes.All[Math.Max(0, TypeIndex)], opening);
        var ok = await RunAsync(async () =>
        {
            var saved = _id is { } id ? await accounts.UpdateAsync(id, input) : await accounts.CreateAsync(input);
            if (IsDefault && !_wasDefault)
                await accounts.SetDefaultAccountAsync(saved.Id);
        });
        if (ok)
        {
            NotifyDataChanged();
            await navigation.GoBackAsync();
        }
    }

    [RelayCommand]
    private async Task ToggleArchivedAsync()
    {
        if (_id is not { } id)
            return;
        if (await RunAsync(() => accounts.SetArchivedAsync(id, !IsArchived)))
        {
            NotifyDataChanged();
            await navigation.GoBackAsync();
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_id is not { } id)
            return;
        if (!await Dialogs.ConfirmAsync("Konto löschen?", "Nur möglich, wenn das Konto nie benutzt wurde. Sonst bitte archivieren.", "Löschen"))
            return;
        if (await RunAsync(() => accounts.DeleteAsync(id)))
        {
            NotifyDataChanged();
            await navigation.GoBackAsync();
        }
    }

    // Interim until Money.TryParseSigned exists (core request R2); then this method goes away.
    private static bool TryParseSigned(string text, out long cents)
    {
        var s = text.Trim();
        var negative = s.StartsWith('-') || s.StartsWith('−');
        if (negative)
            s = s[1..].TrimStart();
        if (!Money.TryParse(s, out cents))   // rejects "" (a lone minus) and a second sign
            return false;
        if (negative)
            cents = -cents;
        return true;
    }
}
