namespace Haushalt.App.Services;

public static class Routes
{
    public const string Entry = "entry";
    public const string Transactions = "transactions";
    public const string Overview = "overview";
    public const string More = "more";
    public const string EditTransaction = "edit-transaction";
    public const string Accounts = "accounts";
    public const string EditAccount = "edit-account";
    public const string Categories = "categories";
    public const string EditCategory = "edit-category";
    public const string Backup = "backup";
}

public interface INavigationService
{
    Task GoToAsync(string route, IDictionary<string, object>? parameters = null);
    Task GoBackAsync();
}

public sealed class ShellNavigationService : INavigationService
{
    public Task GoToAsync(string route, IDictionary<string, object>? parameters = null) =>
        parameters is null ? Shell.Current.GoToAsync(route) : Shell.Current.GoToAsync(route, parameters);

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
