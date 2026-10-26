using System.Text.RegularExpressions;
using Haushalt.Core;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

public sealed partial class CategoryService(HaushaltDatabase database) : ICategoryService
{
    /// <summary>Usage window for the entry grid ("recently/frequently used first").</summary>
    internal const int RecentDays = 90;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();

    public async Task<IReadOnlyList<Category>> ListAsync(CategoryKind? kind = null, bool includeArchived = false, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var categories = await db.Categories.AsNoTracking()
            .Where(c => (kind == null || c.Kind == kind) && (includeArchived || !c.IsArchived))
            .ToListAsync(ct);
        return Sorted(categories);
    }

    public async Task<Category> GetAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        return await db.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct)
               ?? throw new NotFoundException("Kategorie", id);
    }

    public async Task<Category> CreateAsync(CategoryInput input, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var existing = await db.Categories.Where(c => c.Kind == input.Kind).Select(c => c.Name).ToListAsync(ct);
        var name = Names.Require(input.Name, "Kategorie", existing);
        var maxSort = await db.Categories.Where(c => c.Kind == input.Kind).MaxAsync(c => (int?)c.SortOrder, ct) ?? -1;
        var now = database.UtcNow;
        var category = new Category
        {
            Name = name,
            Kind = input.Kind,
            Color = ValidColor(input.Color),
            Icon = Names.Verbatim(input.Icon),
            SortOrder = maxSort + 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return category;
    }

    public async Task<Category> UpdateAsync(long id, CategoryInput input, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var category = await Find(db, id, ct);
        var existing = await db.Categories.Where(c => c.Kind == input.Kind && c.Id != id).Select(c => c.Name).ToListAsync(ct);
        var name = Names.Require(input.Name, "Kategorie", existing);

        // Invariant 4: a used category cannot change its kind.
        if (category.Kind != input.Kind && await db.Transactions.AnyAsync(t => t.CategoryId == id, ct))
            throw new ValidationFailedException($"Kategorie „{category.Name}“ hat Buchungen, ihre Art kann nicht geändert werden.");

        if (category.Kind != input.Kind)
        {
            var maxSort = await db.Categories.Where(c => c.Kind == input.Kind).MaxAsync(c => (int?)c.SortOrder, ct) ?? -1;
            category.SortOrder = maxSort + 1;
        }

        category.Name = name;
        category.Kind = input.Kind;
        category.Color = ValidColor(input.Color);
        category.Icon = Names.Verbatim(input.Icon);
        category.UpdatedAt = database.UtcNow;
        await db.SaveChangesAsync(ct);
        return category;
    }

    public async Task SetArchivedAsync(long id, bool archived, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var category = await Find(db, id, ct);
        if (category.IsArchived == archived)
            return;
        category.IsArchived = archived;
        category.UpdatedAt = database.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task ReorderAsync(CategoryKind kind, IReadOnlyList<long> orderedIds, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var categories = await db.Categories.Where(c => c.Kind == kind).ToListAsync(ct);
        foreach (var foreign in orderedIds.Where(i => categories.All(c => c.Id != i)))
        {
            if (await db.Categories.AnyAsync(c => c.Id == foreign, ct))
                throw new ValidationFailedException($"Kategorie {foreign} gehört nicht zur Art {kind}.");
        }

        Ordering.Apply(categories, orderedIds, c => c.Id, c => c.SortOrder, (c, s) => c.SortOrder = s, "Kategorie", database.UtcNow,
            (c, t) => c.UpdatedAt = t);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var category = await Find(db, id, ct);
        if (await db.Transactions.AnyAsync(t => t.CategoryId == id, ct)
            || await db.Budgets.AnyAsync(b => b.CategoryId == id, ct)
            || await db.Categories.AnyAsync(c => c.ParentId == id, ct))
            throw new ValidationFailedException($"Kategorie „{category.Name}“ wird verwendet und kann nur archiviert werden.");

        db.Categories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CategoryChoice>> GetChoicesForEntryAsync(CategoryKind kind, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var categories = await db.Categories.AsNoTracking().Where(c => c.Kind == kind && !c.IsArchived).ToListAsync(ct);
        var ids = categories.Select(c => c.Id).ToList();
        var since = database.Today.AddDays(-RecentDays);

        var uses = await db.Transactions.AsNoTracking()
            .Where(t => t.DeletedAt == null && t.CategoryId != null && ids.Contains(t.CategoryId.Value))
            .GroupBy(t => t.CategoryId!.Value)
            .Select(g => new
            {
                CategoryId = g.Key,
                Recent = g.Count(t => t.BookedOn >= since),
                Last = g.Max(t => t.BookedOn),
            })
            .ToDictionaryAsync(x => x.CategoryId, ct);

        return categories
            .Select(c => uses.TryGetValue(c.Id, out var u)
                ? new CategoryChoice(c, u.Recent, u.Last)
                : new CategoryChoice(c, 0, null))
            .OrderByDescending(c => c.RecentUseCount > 0)
            .ThenByDescending(c => c.RecentUseCount)
            .ThenByDescending(c => c.RecentUseCount > 0 ? c.LastUsedOn : null)
            .ThenBy(c => c.Category.SortOrder)
            .ThenBy(c => c.Category.Name, Names.Comparer)
            .ToList();
    }

    internal static List<Category> Sorted(IEnumerable<Category> categories) =>
        categories.OrderBy(c => c.Kind).ThenBy(c => c.SortOrder).ThenBy(c => c.Name, Names.Comparer).ToList();

    private static string? ValidColor(string? color)
    {
        if (string.IsNullOrEmpty(color))
            return null;
        if (!ColorPattern().IsMatch(color))
            throw new ValidationFailedException($"Farbe „{color}“ ist kein Wert im Format #RRGGBB.");
        return color.ToUpperInvariant();
    }

    private static async Task<Category> Find(HaushaltDbContext db, long id, CancellationToken ct) =>
        await db.Categories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Kategorie", id);
}
