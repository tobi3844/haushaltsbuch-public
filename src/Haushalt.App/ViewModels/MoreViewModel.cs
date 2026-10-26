using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;

namespace Haushalt.App.ViewModels;

/// <summary>Entry point to master data and backup.</summary>
public sealed partial class MoreViewModel(INavigationService navigation)
{
    public string VersionText { get; } = $"Version {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";

    [RelayCommand]
    private Task OpenAsync(string route) => navigation.GoToAsync(route);
}
