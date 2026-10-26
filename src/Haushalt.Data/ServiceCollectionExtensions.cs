using Haushalt.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Haushalt.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the database and all services as singletons. Call <see cref="HaushaltDatabase.MigrateAsync"/> at startup.</summary>
    public static IServiceCollection AddHaushaltData(this IServiceCollection services, string databasePath, string backupDirectory)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(sp => new HaushaltDatabase(databasePath, backupDirectory, sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IAccountService, AccountService>();
        services.AddSingleton<ICategoryService, CategoryService>();
        services.AddSingleton<ITransactionService, TransactionService>();
        services.AddSingleton<IReportService, ReportService>();
        services.AddSingleton<IBackupService, BackupService>();
        return services;
    }
}
