namespace Haushalt.App.Services;

/// <summary>Dialogs and blocking notices, abstracted so view models stay free of MAUI pages.</summary>
public interface IDialogService
{
    Task AlertAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel = "Abbrechen");

    /// <summary>Shows an action sheet; returns the chosen option or null when cancelled.</summary>
    Task<string?> ChooseAsync(string title, IReadOnlyList<string> options);

    /// <summary>Covers the whole app (tabs included) until disposed.</summary>
    Task<IAsyncDisposable> ShowBlockingAsync(string message);
}

public sealed class DialogService : IDialogService
{
    private static Page? CurrentPage =>
        Application.Current?.Windows.FirstOrDefault()?.Page is { } root
            ? root.Navigation.ModalStack.LastOrDefault() ?? Shell.Current?.CurrentPage ?? root
            : null;

    public Task AlertAsync(string title, string message) =>
        MainThread.InvokeOnMainThreadAsync(() => CurrentPage?.DisplayAlertAsync(title, message, "OK") ?? Task.CompletedTask);

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel = "Abbrechen") =>
        MainThread.InvokeOnMainThreadAsync(() => CurrentPage?.DisplayAlertAsync(title, message, accept, cancel) ?? Task.FromResult(false));

    public async Task<string?> ChooseAsync(string title, IReadOnlyList<string> options)
    {
        if (CurrentPage is not { } page)
            return null;
        var result = await MainThread.InvokeOnMainThreadAsync(
            () => page.DisplayActionSheetAsync(title, "Abbrechen", null, options.ToArray()));
        return result is not null && options.Contains(result) ? result : null;
    }

    public async Task<IAsyncDisposable> ShowBlockingAsync(string message)
    {
        var page = new Views.BusyPage(message);
        var navigation = Application.Current!.Windows[0].Page!.Navigation;
        await MainThread.InvokeOnMainThreadAsync(() => navigation.PushModalAsync(page, animated: false));
        return new Closer(navigation, page);
    }

    private sealed class Closer(INavigation navigation, Page page) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (navigation.ModalStack.LastOrDefault() == page)
                    await navigation.PopModalAsync(animated: false);
            });
        }
    }
}
