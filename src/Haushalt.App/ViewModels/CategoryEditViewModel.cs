using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Create or edit one category: name, colour, archive, delete.</summary>
public sealed partial class CategoryEditViewModel(
    AppInitializer init, IDialogService dialogs, ICategoryService categories, INavigationService navigation)
    : ViewModelBase(init, dialogs), IQueryAttributable
{
    private long? _id;
    private string? _icon;   // not edited in phase 1, but must survive an update

    public ObservableCollection<ColorChoice> Colors { get; } = new(Palette.Colors.Select(c => new ColorChoice(c)));

    public bool IsExisting => _id is not null;

    public string Title => (IsExisting ? "Kategorie bearbeiten" : "Neue Kategorie") +
                           (Kind == CategoryKind.Income ? " (Einnahme)" : " (Ausgabe)");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial CategoryKind Kind { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveButtonText))]
    public partial bool IsArchived { get; set; }

    public string ArchiveButtonText => IsArchived ? "Wieder aktivieren" : "Archivieren";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = query.TryGetValue("id", out var id) && id is long value ? value : null;
        if (query.TryGetValue("kind", out var kind) && kind is CategoryKind k)
            Kind = k;
        OnPropertyChanged(nameof(IsExisting));
        OnPropertyChanged(nameof(Title));
        if (_id is null)
            Select(Palette.Colors[Random.Shared.Next(Palette.Colors.Length)]);
        MarkStale();
    }

    protected override async Task LoadAsync()
    {
        if (_id is not { } id)
            return;
        var category = await categories.GetAsync(id);
        Kind = category.Kind;
        Name = category.Name;
        IsArchived = category.IsArchived;
        _icon = category.Icon;
        Select(category.Color);
    }

    [RelayCommand]
    private void PickColor(ColorChoice choice) => Select(choice.Hex);

    private void Select(string? hex)
    {
        foreach (var c in Colors)
            c.IsSelected = string.Equals(c.Hex, hex, StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var color = Colors.FirstOrDefault(c => c.IsSelected)?.Hex;
        var input = new CategoryInput(Name, Kind, color, _icon);
        if (await RunAsync(() => _id is { } id ? categories.UpdateAsync(id, input) : categories.CreateAsync(input)))
        {
            NotifyDataChanged();
            await navigation.GoBackAsync();
        }
    }

    [RelayCommand]
    private async Task ToggleArchivedAsync()
    {
        if (_id is not { } id)
            return;
        if (await RunAsync(() => categories.SetArchivedAsync(id, !IsArchived)))
        {
            NotifyDataChanged();
            await navigation.GoBackAsync();
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_id is not { } id)
            return;
        if (!await Dialogs.ConfirmAsync("Kategorie löschen?", "Nur möglich, wenn die Kategorie nie benutzt wurde. Sonst bitte archivieren.", "Löschen"))
            return;
        if (await RunAsync(() => categories.DeleteAsync(id)))
        {
            NotifyDataChanged();
            await navigation.GoBackAsync();
        }
    }
}

public sealed partial class ColorChoice(string hex) : ObservableObject
{
    public string Hex { get; } = hex;
    public Color Color { get; } = Color.FromArgb(hex);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
