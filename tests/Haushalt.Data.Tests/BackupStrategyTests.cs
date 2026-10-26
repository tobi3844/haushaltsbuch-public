using Haushalt.Core;

namespace Haushalt.Data.Tests;

public class BackupStrategyTests : IDisposable
{
    private readonly TestDb _t = new();

    public void Dispose() => _t.Dispose();

    private async Task Change(long cents = 100)
    {
        var giro = (await _t.Accounts.ListAsync()).FirstOrDefault()?.Id ?? await _t.Account();
        var food = (await _t.Categories.ListAsync(CategoryKind.Expense)).FirstOrDefault()?.Id ?? await _t.Expense();
        await _t.Transactions.CreateAsync(TransactionInput.Expense(TestDb.Today, cents, giro, food));
    }

    private void NextDay() => _t.Clock.Now = _t.Clock.Now.AddDays(1);

    [Fact]
    public async Task Daily_backup_runs_once_per_day_and_only_when_data_changed()
    {
        await Change();

        var first = await _t.Backups.RunScheduledBackupAsync();
        Assert.NotNull(first);
        Assert.Equal(BackupService.DailyReason, first.Reason);

        await Change();
        Assert.Null(await _t.Backups.RunScheduledBackupAsync()); // same day

        NextDay();
        Assert.NotNull(await _t.Backups.RunScheduledBackupAsync()); // changed yesterday after the backup

        NextDay();
        Assert.Null(await _t.Backups.RunScheduledBackupAsync()); // unchanged: no identical copy
        Assert.Equal(2, _t.Backups.ListAutomaticBackups().Count);
    }

    [Fact]
    public async Task Daily_backup_after_a_restore_captures_the_restored_state()
    {
        await Change(100);
        var source = await _t.Backups.CreateBackupAsync(_t.PathFor("quelle.db"));
        await Change(200);
        var restore = await _t.Backups.RestoreAsync(source);

        var daily = await _t.Backups.RunScheduledBackupAsync();

        Assert.NotNull(daily);
        var backups = _t.Backups.ListAutomaticBackups();
        Assert.Contains(backups, b => b.Path == restore.SafetyBackupPath && b.Reason == "vor-restore");
        Assert.Contains(backups, b => b.Path == daily.Path);
    }

    [Fact]
    public async Task Restore_from_an_automatic_backup_that_the_retention_would_prune_succeeds()
    {
        // Five backups on one day: the oldest survives only through the "5 newest" rule,
        // so the pre-restore safety backup pushes it out (request R1).
        await Change(111);
        var source = await _t.Backups.CreateAutomaticBackupAsync("manuell");
        for (var i = 0; i < 4; i++)
        {
            _t.Clock.Now = _t.Clock.Now.AddMinutes(1);
            await Change();
            await _t.Backups.CreateAutomaticBackupAsync("manuell");
        }

        _t.Clock.Now = _t.Clock.Now.AddMinutes(1);
        var result = await _t.Backups.RestoreAsync(source);

        Assert.Equal(1, result.TransactionCount);
        Assert.Equal(111, (await _t.Transactions.QueryAsync(new TransactionFilter())).Single().AmountCents);
        Assert.True(File.Exists(result.SafetyBackupPath));
        // Retention still runs, just after the restore: the source is now outside every rule.
        Assert.False(File.Exists(source));
    }

    [Fact]
    public async Task Missing_database_is_not_backed_up()
    {
        var empty = new HaushaltDatabase(_t.PathFor("nie-angelegt.db"), _t.PathFor("bk"), _t.Clock);
        Assert.Null(await new BackupService(empty).RunScheduledBackupAsync());
    }

    [Fact]
    public async Task Daily_backups_are_thinned_out_by_the_retention_rules()
    {
        for (var day = 0; day < 40; day++)
        {
            await Change(day + 1);
            await _t.Backups.RunScheduledBackupAsync();
            NextDay();
        }

        var backups = _t.Backups.ListAutomaticBackups();
        // Last run on Dec 4: 14 daily (Nov 21 - Dec 4), plus the newest of October (Oct 31). November is in the daily range.
        Assert.Equal(15, backups.Count);
        Assert.Equal(new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc), backups[0].CreatedAtUtc);
        Assert.Contains(backups, b => b.CreatedAtUtc == new DateTime(2026, 10, 31, 12, 0, 0, DateTimeKind.Utc));
        Assert.Contains(backups, b => b.CreatedAtUtc == new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Export_is_recommended_until_done_and_again_after_two_weeks_with_changes()
    {
        var fresh = await _t.Backups.GetStatusAsync();
        Assert.False(fresh.ExportRecommended); // nothing to lose yet
        Assert.Null(fresh.LastExportUtc);
        Assert.Equal("Haushaltsbuch-2026-10-26.db", fresh.SuggestedExportFileName);

        await Change();
        Assert.True((await _t.Backups.GetStatusAsync()).ExportRecommended);

        var exported = await _t.Backups.ExportBackupAsync(_t.PathFor("teilen/Haushaltsbuch-2026-10-26.db"));
        Assert.True(File.Exists(exported));
        var afterExport = await _t.Backups.GetStatusAsync();
        Assert.False(afterExport.ExportRecommended);
        Assert.Equal(_t.Clock.Now.UtcDateTime, afterExport.LastExportUtc);

        _t.Clock.Now = _t.Clock.Now.AddDays(BackupService.ExportReminderDays + 1);
        Assert.False((await _t.Backups.GetStatusAsync()).ExportRecommended); // old, but unchanged

        await Change();
        Assert.True((await _t.Backups.GetStatusAsync()).ExportRecommended);
    }

    [Fact]
    public async Task Status_reports_automatic_backups()
    {
        await Change();
        await _t.Backups.RunScheduledBackupAsync();
        _t.Clock.Now = _t.Clock.Now.AddMinutes(1);
        await _t.Backups.CreateAutomaticBackupAsync("manuell");

        var status = await _t.Backups.GetStatusAsync();

        Assert.Equal(2, status.AutomaticCount);
        Assert.Equal("manuell", status.LatestAutomatic!.Reason);
        Assert.True(status.AutomaticBytes > 0);
        Assert.False(File.Exists(_t.PathFor("backups/status-snapshot.tmp")));
    }
}
