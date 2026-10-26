using Haushalt.App.ViewModels;

namespace Haushalt.App.Views;

public partial class OverviewPage : ContentPage
{
    private readonly OverviewViewModel _viewModel;

    public OverviewPage(OverviewViewModel viewModel)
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
