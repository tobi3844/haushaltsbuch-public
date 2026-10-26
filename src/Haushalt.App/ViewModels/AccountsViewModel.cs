using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Account list: create, open for edit, reorder by drag and drop, show archived.</summary>
public sealed partial class AccountsViewModel(
    AppInitializer init, IDialogService dialogs, IAccountService accounts, IReportService reports, INavigationService navigation)
    : ViewModelBase(init, dialogs)
{
    public ObservableCollection<AccountRow> Accounts { get; } = [];

    [ObservableProperty]
    public partial bool ShowArchived { get; set; }

    partial void OnShowArchivedChanged(bool value) => _ = RunAsync(LoadAsync);

    protected override async Task LoadAsync()
    {
        var list = await accounts.ListAsync(ShowArchived);
        var balances = (await reports.GetBalancesAsync(includeArchived: true)).ToDictionary(b => b.AccountId, b => b.BalanceCents);
        var defaultId = await accounts.GetDefaultAccountIdAsync();
        Accounts.Clear();
        foreach (var a in list)
            Accounts.Add(new AccountRow(a, balances.GetValueOrDefault(a.Id), a.Id == defaultId));
    }

    [RelayCommand]
    private Task AddAsync() => navigation.GoToAsync(Routes.EditAccount);

    [RelayCommand]
    private Task EditAsync(AccountRow row) =>
        navigation.GoToAsync(Routes.EditAccount, new Dictionary<string, object> { ["id"] = row.Id });

    /// <summary>Persists the order after a drag and drop in the list.</summary>
    [RelayCommand]
    private async Task SaveOrderAsync()
    {
        if (await RunAsync(() => accounts.ReorderAsync(Accounts.Select(a => a.Id).ToList())))
            NotifyDataChanged();
    }
}

public sealed class AccountRow(Account account, long balanceCents, bool isDefault)
{
    public long Id { get; } = account.Id;
    public string Name { get; } = account.Name;
    public string TypeText { get; } = AccountTypes.Label(account.Type) + (isDefault ? " · Standardkonto" : "");
    public string BalanceText { get; } = Money.Format(balanceCents);
    public bool IsArchived { get; } = account.IsArchived;
    public double Opacity => IsArchived ? 0.5 : 1;
}

public static class AccountTypes
{
    public static readonly IReadOnlyList<AccountType> All = Enum.GetValues<AccountType>();

    public static string Label(AccountType type) => type switch
    {
        AccountType.Cash => "Bargeld",
        AccountType.Bank => "Bankkonto",
        AccountType.Card => "Karte",
        AccountType.Savings => "Sparkonto",
        _ => "Sonstiges",
    };
}
