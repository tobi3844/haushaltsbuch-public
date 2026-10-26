using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>
/// Common plumbing: error display, reload-on-appearing after data changes elsewhere.
/// Business errors (<see cref="DomainException"/>) carry German, displayable messages.
/// Anything else is a bug or an I/O failure: it is shown and logged, never silently dropped.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject, IRecipient<DataChangedMessage>
{
    protected AppInitializer Init { get; }
    private bool _stale = true;

    protected ViewModelBase(AppInitializer init, IDialogService dialogs)
    {
        Init = init;
        Dialogs = dialogs;
        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    protected IDialogService Dialogs { get; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public void Receive(DataChangedMessage message) => _stale = true;

    protected static void NotifyDataChanged() => WeakReferenceMessenger.Default.Send(new DataChangedMessage());

    /// <summary>Called by the page on every appearance. Reloads only when data changed since the last load.</summary>
    public async Task OnAppearingAsync()
    {
        if (!_stale)
        {
            await OnReappearingAsync();
            return;
        }

        if (await RunAsync(LoadAsync))
            _stale = false;
    }

    /// <summary>Forces a reload on the next appearance.</summary>
    protected void MarkStale() => _stale = true;

    protected abstract Task LoadAsync();

    protected virtual Task OnReappearingAsync() => Task.CompletedTask;

    /// <summary>Runs an action after the database is ready. Returns false if it failed (error already shown).</summary>
    protected async Task<bool> RunAsync(Func<Task> action)
    {
        try
        {
            await Init.EnsureInitializedAsync();
            await action();
            return true;
        }
        catch (ValidationFailedException ex)
        {
            await Dialogs.AlertAsync("Nicht möglich", string.Join("\n", ex.Errors));
        }
        catch (DomainException ex)
        {
            await Dialogs.AlertAsync("Nicht möglich", ex.Message);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await Dialogs.AlertAsync("Unerwarteter Fehler", ex.GetType().Name + ": " + ex.Message);
        }

        return false;
    }
}
