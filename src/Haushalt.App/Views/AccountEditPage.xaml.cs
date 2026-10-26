using Haushalt.App.ViewModels;

namespace Haushalt.App.Views;

public partial class AccountEditPage : ContentPage
{
    private readonly AccountEditViewModel _viewModel;

    public AccountEditPage(AccountEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.OnAppearingAsync();
    }
}
