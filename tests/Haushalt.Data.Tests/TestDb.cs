using Haushalt.Core;
using Microsoft.Data.Sqlite;

namespace Haushalt.Data.Tests;

public sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

/// <summary>A migrated database in its own temp directory, plus all services wired to it.</summary>
public sealed class TestDb : IDisposable
{
    public static readonly DateOnly Today = new(2026, 10, 26);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"haushalt-data-{Guid.NewGuid():N}");

    public TestDb()
    {
        Directory.CreateDirectory(_dir);
        Clock = new FakeClock(new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero));
        Database = new HaushaltDatabase(Path.Combine(_dir, "haushalt.db"), Path.Combine(_dir, "backups"), Clock);
        Database.MigrateAsync().GetAwaiter().GetResult();
        Accounts = new AccountService(Database);
        Categories = new CategoryService(Database);
        Transactions = new TransactionService(Database);
        Reports = new ReportService(Database);
        Backups = new BackupService(Database);
    }

    public FakeClock Clock { get; }
    public HaushaltDatabase Database { get; }
    public AccountService Accounts { get; }
    public CategoryService Categories { get; }
    public TransactionService Transactions { get; }
    public ReportService Reports { get; }
    public BackupService Backups { get; }

    public string PathFor(string fileName) => Path.Combine(_dir, fileName);

    public async Task<long> Account(string name = "Giro", long opening = 0) =>
        (await Accounts.CreateAsync(new AccountInput(name, AccountType.Bank, opening))).Id;

    public async Task<long> Expense(string name = "Lebensmittel") =>
        (await Categories.CreateAsync(new CategoryInput(name, CategoryKind.Expense))).Id;

    public async Task<long> Income(string name = "Gehalt") =>
        (await Categories.CreateAsync(new CategoryInput(name, CategoryKind.Income))).Id;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // Best effort; temp files are harmless.
        }
    }
}
