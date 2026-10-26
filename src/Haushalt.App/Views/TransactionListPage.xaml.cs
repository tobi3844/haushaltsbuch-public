using Haushalt.App.ViewModels;

namespace Haushalt.App.Views;

public partial class TransactionListPage : ContentPage
{
    private readonly TransactionListViewModel _viewModel;

    public TransactionListPage(TransactionListViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.OnAppearingAsync();
    }

    // Swipe items are not part of the visual tree, so they cannot reach the page's view model
    // through a relative binding. These handlers only forward to the commands.
    private void OnDeleteInvoked(object? sender, EventArgs e)
    {
        if (sender is SwipeItem { BindingContext: TransactionRowViewModel row })
            _viewModel.DeleteCommand.Execute(row);
    }

    private void OnEditInvoked(object? sender, EventArgs e)
    {
        if (sender is SwipeItem { BindingContext: TransactionRowViewModel row })
            _viewModel.EditCommand.Execute(row);
    }
}
