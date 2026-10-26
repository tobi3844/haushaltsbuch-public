using Haushalt.Core;

namespace Haushalt.Core.Tests;

public class BackupRetentionTests
{
    private static readonly DateTime Now = new(2026, 10, 26, 12, 0, 0, DateTimeKind.Utc);

    private static BackupFile At(DateTime utc, string reason = "taeglich") =>
        new($"/b/{utc:yyyyMMdd-HHmmss}-{reason}.db", utc, 1) { Reason = reason };

    private static List<BackupFile> Kept(IReadOnlyList<BackupFile> all, TimeZoneInfo? zone = null)
    {
        var deleted = BackupRetention.SelectForDeletion(all, Now, zone ?? TimeZoneInfo.Utc);
        return all.Except(deleted).ToList();
    }

    [Fact]
    public void Few_backups_are_all_kept()
    {
        var all = Enumerable.Range(0, 5).Select(i => At(Now.AddYears(-i * 3))).ToList();
        Assert.Empty(BackupRetention.SelectForDeletion(all, Now, TimeZoneInfo.Utc));
    }

    [Fact]
    public void Three_years_of_daily_backups_thin_out_to_days_months_and_years()
    {
        var all = Enumerable.Range(0, 3 * 365).Select(d => At(Now.AddDays(-d))).ToList();

        var kept = Kept(all);

        // 14 daily (covers the 5 newest), the 12 month buckets add 11 older months, then one per older year.
        var days = kept.Select(b => DateOnly.FromDateTime(b.CreatedAtUtc)).ToHashSet();
        for (var d = 0; d < BackupRetention.DailyDays; d++)
            Assert.Contains(DateOnly.FromDateTime(Now.AddDays(-d)), days);
        Assert.DoesNotContain(DateOnly.FromDateTime(Now.AddDays(-BackupRetention.DailyDays)), days);

        var months = kept.Select(b => (b.CreatedAtUtc.Year, b.CreatedAtUtc.Month)).Distinct().ToList();
        for (var m = 0; m < BackupRetention.MonthlyMonths; m++)
        {
            var month = Now.AddMonths(-m);
            Assert.Contains((month.Year, month.Month), months);
        }

        Assert.Equal([2026, 2025, 2024, 2023], kept.Select(b => b.CreatedAtUtc.Year).Distinct().Order().Reverse());
        Assert.Equal(14 + 11 + 2, kept.Count);
        // Older years keep their newest backup, i.e. the state at year end.
        Assert.Contains(kept, b => b.CreatedAtUtc == new DateTime(2024, 12, 31, 12, 0, 0, DateTimeKind.Utc));
        Assert.Contains(kept, b => b.CreatedAtUtc == new DateTime(2023, 12, 31, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void The_newest_backup_of_each_bucket_survives()
    {
        var morning = At(Now.AddDays(-20).AddHours(-3));
        var evening = At(Now.AddDays(-20).AddHours(5));
        var filler = Enumerable.Range(0, 10).Select(d => At(Now.AddDays(-d))).ToList();
        var newestOfSeptember = At(new DateTime(2026, 9, 30, 20, 0, 0, DateTimeKind.Utc));
        var olderSeptember = At(new DateTime(2026, 9, 2, 20, 0, 0, DateTimeKind.Utc));

        var kept = Kept([morning, evening, newestOfSeptember, olderSeptember, .. filler]);

        Assert.Contains(newestOfSeptember, kept);
        Assert.DoesNotContain(olderSeptember, kept);
        Assert.DoesNotContain(morning, kept);
    }

    [Fact]
    public void Safety_backups_are_kept_for_ninety_days()
    {
        var daily = Enumerable.Range(0, 200).Select(d => At(Now.AddDays(-d))).ToList();
        var recentSafety = At(Now.AddDays(-89).AddHours(-1), "vor-restore");
        var oldSafety = At(Now.AddDays(-91), "vor-restore");

        var kept = Kept([recentSafety, oldSafety, .. daily]);

        Assert.Contains(recentSafety, kept);
        Assert.DoesNotContain(oldSafety, kept);
    }

    [Fact]
    public void Day_buckets_use_the_local_time_zone()
    {
        // Oct 20 2026 is summer time in Vienna (UTC+2): 21:00 UTC is still Oct 20, 23:30 UTC is already Oct 21.
        var vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
        var evening = At(new DateTime(2026, 10, 20, 21, 0, 0, DateTimeKind.Utc));
        var afterMidnight = At(new DateTime(2026, 10, 20, 23, 30, 0, DateTimeKind.Utc));
        var newer = Enumerable.Range(22, 5).Select(d => At(new DateTime(2026, 10, d, 12, 0, 0, DateTimeKind.Utc))).ToList();
        List<BackupFile> all = [evening, afterMidnight, .. newer];

        Assert.DoesNotContain(evening, Kept(all, TimeZoneInfo.Utc)); // same UTC day as the later one
        Assert.Contains(evening, Kept(all, vienna)); // its own local day
    }
}
