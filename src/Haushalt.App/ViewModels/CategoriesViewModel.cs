using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Haushalt.App.Services;
using Haushalt.Core;

namespace Haushalt.App.ViewModels;

/// <summary>Category list per kind: create, open for edit, reorder by drag and drop, show archived.</summary>
public sealed partial class CategoriesViewModel(
    AppInitializer init, IDialogService dialogs, ICategoryService categories, INavigationService navigation)
    : ViewModelBase(init, dialogs)
{
    public ObservableCollection<CategoryRow> Categories { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpenseKind), nameof(IsIncomeKind))]
    public partial CategoryKind Kind { get; set; } = CategoryKind.Expense;

    public bool IsExpenseKind => Kind == CategoryKind.Expense;
    public bool IsIncomeKind => Kind == CategoryKind.Income;

    [ObservableProperty]
    public partial bool ShowArchived { get; set; }

    partial void OnShowArchivedChanged(bool value) => _ = RunAsync(LoadAsync);

    protected override async Task LoadAsync()
    {
        var list = await categories.ListAsync(Kind, ShowArchived);
        Categories.Clear();
        foreach (var c in list)
            Categories.Add(new CategoryRow(c));
    }

    [RelayCommand]
    private Task SetKindAsync(CategoryKind kind)
    {
        Kind = kind;
        return RunAsync(LoadAsync);
    }

    [RelayCommand]
    private Task AddAsync() =>
        navigation.GoToAsync(Routes.EditCategory, new Dictionary<string, object> { ["kind"] = Kind });

    [RelayCommand]
    private Task EditAsync(CategoryRow row) =>
        navigation.GoToAsync(Routes.EditCategory, new Dictionary<string, object> { ["id"] = row.Id, ["kind"] = Kind });

    /// <summary>Persists the order after a drag and drop in the list.</summary>
    [RelayCommand]
    private async Task SaveOrderAsync()
    {
        if (await RunAsync(() => categories.ReorderAsync(Kind, Categories.Select(c => c.Id).ToList())))
            NotifyDataChanged();
    }
}

public sealed class CategoryRow(Category category)
{
    public long Id { get; } = category.Id;
    public string Name { get; } = category.Name;
    public Color Color { get; } = Palette.ColorFor(category.Id, category.Color);
    public bool IsArchived { get; } = category.IsArchived;
    public string StateText { get; } = category.IsArchived ? "archiviert" : "";
    public double Opacity => IsArchived ? 0.5 : 1;
}
