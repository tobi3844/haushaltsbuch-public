namespace Haushalt.App.Views;

/// <summary>Modal cover that blocks every interaction, including the hardware back button.</summary>
public sealed class BusyPage : ContentPage
{
    public BusyPage(string message)
    {
        Content = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Spacing = 16,
            Children =
            {
                new ActivityIndicator { IsRunning = true, Color = Color.FromArgb("#1E6B52") },
                new Label { Text = message, HorizontalOptions = LayoutOptions.Center },
            },
        };
    }

    protected override bool OnBackButtonPressed() => true;
}
