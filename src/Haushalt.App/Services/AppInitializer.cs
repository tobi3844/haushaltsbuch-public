using Haushalt.Core;
using Haushalt.Data;

namespace Haushalt.App.Services;

/// <summary>
/// Runs the database migration exactly once before the first service call (core-api section 6)
/// and the scheduled on-device backup after start and on every return to the foreground.
/// </summary>
public sealed class AppInitializer(HaushaltDatabase database, IBackupService backups, IDialogService dialogs)
{
    private readonly Lazy<Task> _migration = new(() => database.MigrateAsync());

    /// <summary>True while a restore runs. No other service call may happen then (core-api section 5).</summary>
    public bool IsRestoring { get; set; }

    public Task EnsureInitializedAsync() => _migration.Value;

    /// <summary>Fire and forget from lifecycle events. Failures are shown, never swallowed.</summary>
    public async void RunScheduledBackupInBackground()
    {
        try
        {
            await EnsureInitializedAsync();
            if (IsRestoring)
                return;
            await Task.Run(() => backups.RunScheduledBackupAsync());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await dialogs.AlertAsync("Automatische Sicherung fehlgeschlagen", ex.Message);
        }
    }
}
