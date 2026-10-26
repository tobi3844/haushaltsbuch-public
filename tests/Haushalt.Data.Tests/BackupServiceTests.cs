using System.Text;
using Haushalt.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Haushalt.Data.Tests;

public class BackupServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private static readonly DateOnly Day = new(2026, 10, 1);

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Backup_and_restore_round_trip_with_safety_backup_of_the_replaced_state()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 4_719, giro, food) with { Tags = ["Bistro"] });
        var backup = await _t.Backups.CreateBackupAsync(_t.PathFor("export/haushalt-backup.db"));

        // Change state after the backup.
        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 1_000, giro, food));
        await _t.Accounts.CreateAsync(new AccountInput("Neu"));

        var result = await _t.Backups.RestoreAsync(backup);

        Assert.Equal(1, result.TransactionCount);
        Assert.Equal(-4_719, (await _t.Reports.GetBalancesAsync()).Single().BalanceCents);
        Assert.Equal(["Bistro"], (await _t.Transactions.QueryAsync(new TransactionFilter())).Single().Tags);

        // The safety backup holds the state that was replaced.
        Assert.True(File.Exists(result.SafetyBackupPath));
        var safety = new HaushaltDatabase(result.SafetyBackupPath, _t.PathFor("unused"), _t.Clock);
        Assert.Equal(-5_719, (await new ReportService(safety).GetBalancesAsync()).Single(b => b.Name == "Giro").BalanceCents);
        Assert.Contains(_t.Backups.ListAutomaticBackups(), b => b.Path == result.SafetyBackupPath);
    }

    [Fact]
    public async Task Services_keep_working_after_restore()
    {
        var giro = await _t.Account();
        var food = await _t.Expense();
        var backup = await _t.Backups.CreateBackupAsync(_t.PathFor("b.db"));
        await _t.Backups.RestoreAsync(backup);

        await _t.Transactions.CreateAsync(TransactionInput.Expense(Day, 100, giro, food));
        Assert.Equal(-100, (await _t.Reports.GetBalancesAsync()).Single().BalanceCents);
    }

    [Fact]
    public async Task Restore_rejects_a_file_that_is_not_sqlite_and_leaves_data_untouched()
    {
        await _t.Account();
        var path = _t.PathFor("kaputt.db");
        await File.WriteAllTextAsync(path, "not a database");

        await Assert.ThrowsAsync<InvalidBackupException>(() => _t.Backups.RestoreAsync(path));
        await Assert.ThrowsAsync<InvalidBackupException>(() => _t.Backups.RestoreAsync(_t.PathFor("fehlt.db")));
        await Assert.ThrowsAsync<InvalidBackupException>(() => _t.Backups.RestoreAsync(_t.Database.DatabasePath));
        Assert.Single(await _t.Accounts.ListAsync());
        Assert.Empty(_t.Backups.ListAutomaticBackups());
    }

    [Fact]
    public async Task Restore_rejects_a_foreign_sqlite_database()
    {
        var path = _t.PathFor("fremd.db");
        using (var c = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "CREATE TABLE notes (id INTEGER PRIMARY KEY)";
            cmd.ExecuteNonQuery();
        }

        var ex = await Assert.ThrowsAsync<InvalidBackupException>(() => _t.Backups.RestoreAsync(path));
        Assert.Contains("keine Haushaltsbuch-Datenbank", ex.Message);
    }

    [Fact]
    public async Task Restore_rejects_a_backup_from_a_newer_app_version()
    {
        var backup = await _t.Backups.CreateBackupAsync(_t.PathFor("neu.db"));
        using (var c = new SqliteConnection($"Data Source={backup};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('29991231000000_Future', '99.0')";
            cmd.ExecuteNonQuery();
        }

        var ex = await Assert.ThrowsAsync<InvalidBackupException>(() => _t.Backups.RestoreAsync(backup));
        Assert.Contains("neueren App-Version", ex.Message);
    }

    [Fact]
    public async Task Automatic_backups_get_utc_names_and_are_listed_newest_first()
    {
        var first = await _t.Backups.CreateAutomaticBackupAsync("Vor Import!");
        var second = await _t.Backups.CreateAutomaticBackupAsync("Vor Import!");
        _t.Clock.Now = _t.Clock.Now.AddMinutes(1);
        var third = await _t.Backups.CreateAutomaticBackupAsync("manuell");

        Assert.EndsWith("haushalt-20261026-120000-vor-import.db", first);
        Assert.EndsWith("haushalt-20261026-120000-vor-import_2.db", second);
        var list = _t.Backups.ListAutomaticBackups();
        Assert.Equal(third, list[0].Path);
        Assert.Equal(new DateTime(2026, 10, 26, 12, 1, 0, DateTimeKind.Utc), list[0].CreatedAtUtc);
        Assert.Equal(3, list.Count);
    }

    [Fact]
    public async Task Backup_waits_for_a_momentary_lock_instead_of_failing()
    {
        await _t.Account();
        SqliteConnection.ClearAllPools();
        // The database runs in WAL mode, where a plain write transaction does not block readers.
        // Exclusive locking mode does, until the holding connection closes.
        var holder = new SqliteConnection($"Data Source={_t.Database.DatabasePath};Pooling=False");
        holder.Open();
        using (var lockIt = holder.CreateCommand())
        {
            lockIt.CommandText = "PRAGMA locking_mode = EXCLUSIVE; BEGIN EXCLUSIVE; UPDATE accounts SET sort_order = sort_order; COMMIT;";
            lockIt.ExecuteNonQuery();
        }

        var backup = Task.Run(() => _t.Backups.CreateBackupAsync(_t.PathFor("gesperrt.db")));
        await Task.Delay(300);
        Assert.False(backup.IsCompleted); // really blocked, not just fast
        holder.Dispose();

        var path = await backup;
        var copy = new HaushaltDatabase(path, _t.PathFor("unused"), _t.Clock);
        Assert.Single(await new AccountService(copy).ListAsync());
    }

    [Fact]
    public async Task Backup_target_must_differ_from_the_database()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _t.Backups.CreateBackupAsync(_t.Database.DatabasePath));
    }

    [Fact]
    public async Task Csv_export_is_excel_friendly_german_and_skips_deleted_rows()
    {
        var giro = await _t.Account();
        var cash = await _t.Account("Bargeld");
        var food = await _t.Expense();
        var salary = await _t.Income();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 2), 123_456, giro, food) with
        {
            Note = "Sagt \"hallo\"; dann\nTschüss", Tags = ["Bistro", "Bio"],
        });
        await _t.Transactions.CreateAsync(TransactionInput.Income(new DateOnly(2026, 3, 1), 5, giro, salary) with { Note = " Rand " });
        await _t.Transactions.CreateAsync(TransactionInput.Transfer(new DateOnly(2026, 3, 3), 2_000, giro, cash));
        var deleted = await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 3, 4), 1, giro, food));
        await _t.Transactions.DeleteAsync(deleted.Id);
        await _t.Transactions.CreateAsync(TransactionInput.Expense(new DateOnly(2026, 4, 1), 1, giro, food));

        using var stream = new MemoryStream();
        await _t.Backups.ExportCsvAsync(stream, Period.Month(2026, 3));
        var bytes = stream.ToArray();

        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.Equal(
            "Datum;Art;Betrag;Konto;Gegenkonto;Kategorie;Tags;Empfänger;Notiz\r\n" +
            "01.03.2026;Einnahme;0,05;Giro;;Gehalt;;;\" Rand \"\r\n" +
            "02.03.2026;Ausgabe;1234,56;Giro;;Lebensmittel;Bio, Bistro;;\"Sagt \"\"hallo\"\"; dann\nTschüss\"\r\n" +
            "03.03.2026;Umbuchung;20,00;Giro;Bargeld;;;;\r\n",
            text);
    }

    [Fact]
    public async Task Registration_resolves_all_services_against_one_database()
    {
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(_t.Clock)
            .AddHaushaltData(_t.Database.DatabasePath, _t.PathFor("backups"))
            .BuildServiceProvider();

        await services.GetRequiredService<HaushaltDatabase>().MigrateAsync();
        var account = await services.GetRequiredService<IAccountService>().CreateAsync(new AccountInput("Giro"));
        Assert.Equal(account.Id, (await services.GetRequiredService<IReportService>().GetBalancesAsync()).Single().AccountId);
        Assert.NotNull(services.GetRequiredService<ICategoryService>());
        Assert.NotNull(services.GetRequiredService<ITransactionService>());
        Assert.NotNull(services.GetRequiredService<IBackupService>());
        Assert.Same(_t.Clock, services.GetRequiredService<HaushaltDatabase>().Clock);
    }
}
