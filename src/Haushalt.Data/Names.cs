using System.Globalization;
using Haushalt.Core;

namespace Haushalt.Data;

/// <summary>Name rules for accounts, categories and tags. Comparisons run in memory so umlauts compare correctly.</summary>
internal static class Names
{
    public static readonly StringComparer Comparer = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    public static string Require(string? name, string what, IEnumerable<string> existing)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            throw new ValidationFailedException($"{what}: Name darf nicht leer sein.");
        if (existing.Contains(trimmed, Comparer))
            throw new ValidationFailedException($"{what} „{trimmed}“ existiert bereits.");
        return trimmed;
    }

    public static IReadOnlyList<string> NormalizeTags(IEnumerable<string>? tags) =>
        (tags ?? [])
        .Select(t => t?.Trim() ?? "")
        .Where(t => t.Length > 0)
        .Distinct(Comparer)
        .ToList();

    /// <summary>Notes and payees are stored verbatim (F7); only the empty string becomes null.</summary>
    public static string? Verbatim(string? text) => string.IsNullOrEmpty(text) ? null : text;
}
