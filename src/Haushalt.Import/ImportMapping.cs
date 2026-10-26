using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Haushalt.Core;

namespace Haushalt.Import;

/// <summary>
/// Editable mapping from names in the export to accounts/categories in the database.
/// Several source categories may map to the same target name to merge them.
/// </summary>
public sealed class ImportMapping
{
    public List<AccountMapping> Accounts { get; set; } = [];
    public List<CategoryMapping> Categories { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static ImportMapping Load(string path) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<ImportMapping>(File.ReadAllText(path), JsonOptions) ?? new ImportMapping()
            : new ImportMapping();

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    /// <summary>Adds identity entries for names not yet in the mapping. Returns a description of each addition.</summary>
    public List<string> AddMissing(IEnumerable<ParsedRow> rows)
    {
        var added = new List<string>();
        foreach (var account in rows.SelectMany(r => new[] { r.Account, r.CounterAccount }).OfType<string>().Distinct())
        {
            if (Accounts.Any(a => a.Source == account))
                continue;
            Accounts.Add(new AccountMapping { Source = account, Name = account });
            added.Add($"Konto '{account}'");
        }

        foreach (var (kind, name) in rows.Where(r => r.Category is not null).Select(r => (ToCategoryKind(r.Kind), r.Category!)).Distinct())
        {
            if (Categories.Any(c => c.Kind == kind && c.Source == name))
                continue;
            Categories.Add(new CategoryMapping { Source = name, Kind = kind, Name = name });
            added.Add($"Kategorie '{name}' ({kind})");
        }

        return added;
    }

    public AccountMapping Account(string source) =>
        Accounts.SingleOrDefault(a => a.Source == source)
        ?? throw new InvalidOperationException($"Konto '{source}' fehlt im Mapping.");

    public CategoryMapping Category(TransactionKind kind, string source) =>
        Categories.SingleOrDefault(c => c.Kind == ToCategoryKind(kind) && c.Source == source)
        ?? throw new InvalidOperationException($"Kategorie '{source}' fehlt im Mapping.");

    public static CategoryKind ToCategoryKind(TransactionKind kind) =>
        kind == TransactionKind.Income ? CategoryKind.Income : CategoryKind.Expense;
}

public sealed class AccountMapping
{
    public required string Source { get; set; }
    public required string Name { get; set; }
    public AccountType Type { get; set; } = AccountType.Other;

    /// <summary>Opening balance in EUR (not part of the export, see docs/offene-fragen.md F2).</summary>
    public decimal OpeningBalance { get; set; }
}

public sealed class CategoryMapping
{
    public required string Source { get; set; }
    public CategoryKind Kind { get; set; }
    public required string Name { get; set; }
}
