using Haushalt.App.ViewModels;

namespace Haushalt.App.Views;

public partial class EntryPage : ContentPage
{
    private readonly EntryViewModel _viewModel;

    public EntryPage(EntryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _viewModel.FocusAmountRequested += (_, _) => FocusAmount();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.OnAppearingAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        AmountEntry.Unfocus();
    }

    // Pure view concern: cursor and soft keyboard. The short delay lets Android finish the
    // page transition; focusing earlier is silently ignored and the keyboard stays closed.
    private void FocusAmount() =>
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150), async () =>
        {
            if (!AmountEntry.IsLoaded)
                return;
            AmountEntry.Focus();
            AmountEntry.CursorPosition = AmountEntry.Text?.Length ?? 0;
            await AmountEntry.ShowSoftInputAsync(CancellationToken.None);
        });
}
