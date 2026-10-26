using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>
/// Backup status, export off the device (.db and CSV via the share sheet), restore from a picked
/// file or from an automatic on-device backup. See core-api section 5 "Backup-Strategie".
/// </summary>
public sealed partial class BackupViewModel(
    AppInitializer init, IDialogService dialogs, IBackupService backups, IFileService files, TimeProvider clock)
    : ViewModelBase(init, dialogs)
{
    private const string DbContentType = "application/octet-stream";

    public ObservableCollection<BackupRow> AutomaticBackups { get; } = [];

    [ObservableProperty]
    public partial string LastExportText { get; set; } = "";

    [ObservableProperty]
    public partial string AutomaticText { get; set; } = "";

    [ObservableProperty]
    public partial bool ExportRecommended { get; set; }

    protected override async Task LoadAsync()
    {
        var status = await backups.GetStatusAsync();
        ExportRecommended = status.ExportRecommended;
        LastExportText = status.LastExportUtc is { } last
            ? $"Zuletzt exportiert: {last.ToLocalTime():dd.MM.yyyy HH:mm}"
            : "Noch nie exportiert";
        AutomaticText = status.LatestAutomatic is { } latest
            ? $"{status.AutomaticCount} automatische Sicherungen auf dem Gerät ({FormatSize(status.AutomaticBytes)}), " +
              $"neueste {latest.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}"
            : "Noch keine automatische Sicherung auf dem Gerät";

        AutomaticBackups.Clear();
        foreach (var file in backups.ListAutomaticBackups())
            AutomaticBackups.Add(new BackupRow(file));
    }

    [RelayCommand]
    private async Task ExportBackupAsync()
    {
        string? path = null;
        var ok = await RunAsync(async () =>
        {
            var status = await backups.GetStatusAsync();
            path = await backups.ExportBackupAsync(Path.Combine(files.CacheDirectory, status.SuggestedExportFileName));
        });
        if (!ok)
            return;

        // The app never sends anything itself; the user picks the target (PC, USB, cloud folder app ...).
        await RunAsync(() => files.ShareAsync(path!, "Haushaltsbuch-Sicherung", DbContentType));
        NotifyDataChanged();   // export reminder on the overview
        await RunAsync(LoadAsync);
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        var path = Path.Combine(files.CacheDirectory, $"haushalt-{clock.Today():yyyy-MM-dd}.csv");
        var ok = await RunAsync(async () =>
        {
            await using var stream = File.Create(path);
            await backups.ExportCsvAsync(stream);
        });
        if (ok)
            await RunAsync(() => files.ShareAsync(path, "Haushaltsbuch als CSV", "text/csv"));
    }

    [RelayCommand]
    private async Task RestoreFromFileAsync()
    {
        string? copy = null;
        if (!await RunAsync(async () => copy = await files.PickToCacheAsync("Sicherung (.db) wählen")) || copy is null)
            return;
        await RestoreAsync(copy, "Die gewählte Datei ersetzt alle Daten in der App.");
    }

    [RelayCommand]
    private async Task RestoreFromAutomaticAsync(BackupRow row)
    {
        // Work on a copy: the restore writes a safety backup first, and the following clean-up
        // of old automatic backups could otherwise remove the very file being restored.
        var copy = Path.Combine(files.CacheDirectory, "restore-" + Guid.NewGuid().ToString("N") + ".db");
        if (!await RunAsync(() => Task.Run(() => File.Copy(row.Path, copy))))
            return;
        await RestoreAsync(copy, $"Der Stand vom {row.DateText} ersetzt alle Daten in der App.");
    }

    private async Task RestoreAsync(string path, string what)
    {
        try
        {
            if (!await Dialogs.ConfirmAsync("Daten wiederherstellen?",
                    what + " Der aktuelle Stand wird vorher automatisch gesichert.", "Wiederherstellen"))
                return;

            RestoreResult? result = null;
            Init.IsRestoring = true;
            try
            {
                // Modal and blocking: no other service call may run during a restore (core-api section 5).
                await using (await Dialogs.ShowBlockingAsync("Wird wiederhergestellt …"))
                    await RunAsync(async () => result = await Task.Run(() => backups.RestoreAsync(path)));
            }
            finally
            {
                Init.IsRestoring = false;
            }

            // Reload every view, whether the restore succeeded or not.
            NotifyDataChanged();
            await RunAsync(LoadAsync);
            if (result is not null)
            {
                await Dialogs.AlertAsync("Wiederhergestellt",
                    $"{result.TransactionCount:N0} Buchungen eingespielt.\n\nDer vorherige Stand liegt als automatische Sicherung vor.");
            }
        }
        finally
        {
            TryDelete(path);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException ex)
        {
            // Only a temporary copy in the cache directory; Android clears it when space runs low.
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    internal static string FormatSize(long bytes) =>
        bytes >= 1024 * 1024 ? $"{bytes / (1024m * 1024m):0.0} MB" : $"{Math.Max(1, bytes / 1024)} KB";
}

public sealed class BackupRow(BackupFile file)
{
    public string Path { get; } = file.Path;
    public string DateText { get; } = file.CreatedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");

    public string ReasonText { get; } = file.Reason switch
    {
        "taeglich" => "Tägliche Sicherung",
        "vor-restore" => "Vor Wiederherstellung",
        "" => "Sicherung",
        var other => other,
    } + " · " + BackupViewModel.FormatSize(file.SizeBytes);
}
