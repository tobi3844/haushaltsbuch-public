using CommunityToolkit.Mvvm.ComponentModel;

namespace Haushalt.App.ViewModels;

/// <summary>One tile in the entry grid: a category (expense/income) or a target account (transfer).</summary>
public sealed partial class EntryTile(long id, string name, string? color) : ObservableObject
{
    public long Id { get; } = id;
    public string Name { get; } = name;

    /// <summary>Category colour, or a stable colour derived from the id when none is set.</summary>
    public Color Color { get; } = Palette.ColorFor(id, color);

    public string Initials { get; } = MakeInitials(name);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    private static string MakeInitials(string name)
    {
        var words = name.Split([' ', '-', '/', '&'], StringSplitOptions.RemoveEmptyEntries);
        return words.Length switch
        {
            0 => "?",
            1 => words[0][..Math.Min(2, words[0].Length)],
            _ => string.Concat(words[0][0], words[1][0]),
        };
    }
}

public static class Palette
{
    /// <summary>Choices offered when editing a category colour.</summary>
    public static readonly string[] Colors =
    [
        "#C0392B", "#E74C3C", "#D35400", "#E67E22", "#B7950B", "#27AE60",
        "#16A085", "#2980B9", "#3498DB", "#8E44AD", "#C2185B", "#6D4C41",
        "#2C3E50", "#7F8C8D",
    ];

    public static Color ColorFor(long id, string? color) =>
        color is not null && Color.TryParse(color, out var parsed) ? parsed : Color.FromArgb(Colors[(int)(Math.Abs(id) % Colors.Length)]);
}
