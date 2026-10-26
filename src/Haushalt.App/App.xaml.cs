using Haushalt.App.Services;

namespace Haushalt.App;

public partial class App : Application
{
    // After this long in the background the app reopens on the entry tab, ready to book.
    private static readonly TimeSpan BackToEntryAfter = TimeSpan.FromMinutes(2);

    private readonly AppShell _shell;
    private readonly AppInitializer _init;
    private DateTime? _stoppedAtUtc;

    public App(AppShell shell, AppInitializer init)
    {
        InitializeComponent();
        _shell = shell;
        _init = init;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_shell);
        // Daily on-device backup after start and whenever the app comes back (core-api section 5).
        window.Created += (_, _) => _init.RunScheduledBackupInBackground();
        window.Stopped += (_, _) => _stoppedAtUtc = DateTime.UtcNow;
        window.Resumed += async (_, _) =>
        {
            _init.RunScheduledBackupInBackground();
            await ReturnToEntryAsync();
        };
        return window;
    }

    private async Task ReturnToEntryAsync()
    {
        if (_stoppedAtUtc is not { } stoppedAt)
            return;
        _stoppedAtUtc = null;
        // Only from a tab's root page: never throw away a half-edited form or interrupt a restore.
        if (DateTime.UtcNow - stoppedAt < BackToEntryAfter || _init.IsRestoring
            || _shell.Navigation.ModalStack.Count > 0 || _shell.Navigation.NavigationStack.Count > 1)
            return;
        await _shell.GoToAsync("//" + Routes.Entry);
    }
}
