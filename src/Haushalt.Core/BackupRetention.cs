namespace Haushalt.Core;

/// <summary>
/// Which automatic backups to keep. Thins out older backups in calendar buckets of the device's local time:
/// the newest <see cref="KeepNewest"/> always, the newest per day for <see cref="DailyDays"/> days, the newest per
/// month for <see cref="MonthlyMonths"/> months, the newest per year forever, and safety backups taken before a
/// destructive action for <see cref="SafetyDays"/> days.
/// </summary>
public static class BackupRetention
{
    public const int KeepNewest = 5;
    public const int DailyDays = 14;
    public const int MonthlyMonths = 12;
    public const int SafetyDays = 90;

    /// <summary>Reason prefix of backups taken before a destructive action ("vor-restore").</summary>
    public const string SafetyPrefix = "vor-";

    public static bool IsSafetyBackup(BackupFile backup) => backup.Reason.StartsWith(SafetyPrefix, StringComparison.Ordinal);

    public static IReadOnlyList<BackupFile> SelectForDeletion(IReadOnlyList<BackupFile> backups, DateTime nowUtc, TimeZoneInfo zone)
    {
        var ordered = backups.OrderByDescending(b => b.CreatedAtUtc).ThenByDescending(b => b.Path, StringComparer.Ordinal).ToList();
        DateOnly Local(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
        var today = Local(nowUtc);
        var firstDaily = today.AddDays(-(DailyDays - 1));
        var firstMonthly = new DateOnly(today.Year, today.Month, 1).AddMonths(-(MonthlyMonths - 1));

        var keep = new HashSet<BackupFile>(ordered.Take(KeepNewest));
        keep.UnionWith(ordered.Where(b => IsSafetyBackup(b) && nowUtc - b.CreatedAtUtc <= TimeSpan.FromDays(SafetyDays)));

        // "ordered" is newest first, so First() of every bucket is its newest backup.
        keep.UnionWith(ordered.Where(b => Local(b.CreatedAtUtc) >= firstDaily).GroupBy(b => Local(b.CreatedAtUtc)).Select(g => g.First()));
        keep.UnionWith(ordered.Where(b => Local(b.CreatedAtUtc) >= firstMonthly).GroupBy(b => (Local(b.CreatedAtUtc).Year, Local(b.CreatedAtUtc).Month)).Select(g => g.First()));
        keep.UnionWith(ordered.GroupBy(b => Local(b.CreatedAtUtc).Year).Select(g => g.First()));

        return ordered.Where(b => !keep.Contains(b)).ToList();
    }
}
