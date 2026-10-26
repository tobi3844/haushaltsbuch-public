using Haushalt.App.Services;
using Haushalt.App.Views;

namespace Haushalt.App;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(Routes.EditTransaction, typeof(EntryPage));
        Routing.RegisterRoute(Routes.Accounts, typeof(AccountsPage));
        Routing.RegisterRoute(Routes.EditAccount, typeof(AccountEditPage));
        Routing.RegisterRoute(Routes.Categories, typeof(CategoriesPage));
        Routing.RegisterRoute(Routes.EditCategory, typeof(CategoryEditPage));
        Routing.RegisterRoute(Routes.Backup, typeof(BackupPage));
    }
}
