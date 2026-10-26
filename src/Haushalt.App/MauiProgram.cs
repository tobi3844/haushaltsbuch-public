using System.Globalization;
using Haushalt.App.Services;
using Haushalt.App.ViewModels;
using Haushalt.App.Views;
using Haushalt.Data;

namespace Haushalt.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // German UI (E8): month names, number and date formats regardless of the device language.
        var german = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.DefaultThreadCurrentCulture = german;
        CultureInfo.DefaultThreadCurrentUICulture = german;
        CultureInfo.CurrentCulture = german;
        CultureInfo.CurrentUICulture = german;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddHaushaltData(
            databasePath: Path.Combine(FileSystem.AppDataDirectory, "haushalt.db"),
            backupDirectory: Path.Combine(FileSystem.AppDataDirectory, "backups"));

        builder.Services.AddSingleton<AppInitializer>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<INavigationService, ShellNavigationService>();
        builder.Services.AddSingleton<IFileService, FileService>();
        builder.Services.AddSingleton<AppShell>();

        // Tab pages live as long as the shell; pushed pages are created per navigation.
        builder.Services.AddTransient<EntryPage>().AddTransient<EntryViewModel>();
        builder.Services.AddTransient<TransactionListPage>().AddTransient<TransactionListViewModel>();
        builder.Services.AddTransient<OverviewPage>().AddTransient<OverviewViewModel>();
        builder.Services.AddTransient<MorePage>().AddTransient<MoreViewModel>();
        builder.Services.AddTransient<AccountsPage>().AddTransient<AccountsViewModel>();
        builder.Services.AddTransient<AccountEditPage>().AddTransient<AccountEditViewModel>();
        builder.Services.AddTransient<CategoriesPage>().AddTransient<CategoriesViewModel>();
        builder.Services.AddTransient<CategoryEditPage>().AddTransient<CategoryEditViewModel>();
        builder.Services.AddTransient<BackupPage>().AddTransient<BackupViewModel>();

        return builder.Build();
    }
}
