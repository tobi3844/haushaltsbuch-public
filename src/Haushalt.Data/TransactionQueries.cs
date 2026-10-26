using Haushalt.Core;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

/// <summary>Filtering and projection of live (not soft-deleted) transactions, shared by listing and CSV export.</summary>
internal static class TransactionQueries
{
    public static IQueryable<Transaction> Live(HaushaltDbContext db) =>
        db.Transactions.AsNoTracking().Where(t => t.DeletedAt == null);

    public static IQueryable<Transaction> Filter(HaushaltDbContext db, TransactionFilter filter)
    {
        var query = Live(db);

        if (filter.Period is { } period)
            query = query.Where(t => t.BookedOn >= period.From && t.BookedOn <= period.To);
        if (filter.AccountId is { } accountId)
            query = query.Where(t => t.AccountId == accountId || t.CounterAccountId == accountId);
        if (filter.CategoryId is { } categoryId)
            query = query.Where(t => t.CategoryId == categoryId);
        if (filter.Kind is { } kind)
            query = query.Where(t => t.Kind == kind);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            var pattern = "%" + EscapeLike(search) + "%";
            var isAmount = Money.TryParse(search, out var cents) && cents > 0;
            query = query.Where(t =>
                EF.Functions.Like(t.Note, pattern, "\\")
                || EF.Functions.Like(t.Payee, pattern, "\\")
                || db.TransactionTags.Any(tt => tt.TransactionId == t.Id
                                                && db.Tags.Any(tag => tag.Id == tt.TagId && EF.Functions.Like(tag.Name, pattern, "\\")))
                || (isAmount && t.AmountCents == cents));
        }

        return query;
    }

    public static IQueryable<Transaction> Newest(IQueryable<Transaction> query) =>
        query.OrderByDescending(t => t.BookedOn).ThenByDescending(t => t.Id);

    public static async Task<List<TransactionItem>> ToItemsAsync(HaushaltDbContext db, IQueryable<Transaction> query, CancellationToken ct)
    {
        var rows = await (
            from t in query
            join a in db.Accounts on t.AccountId equals a.Id
            join ca in db.Accounts on t.CounterAccountId equals (long?)ca.Id into cag
            from ca in cag.DefaultIfEmpty()
            join c in db.Categories on t.CategoryId equals (long?)c.Id into cg
            from c in cg.DefaultIfEmpty()
            select new { T = t, AccountName = a.Name, CounterName = ca.Name, Category = c }
        ).ToListAsync(ct);

        var ids = rows.Select(r => r.T.Id).ToList();
        var tags = (await (
                from tt in db.TransactionTags
                join tag in db.Tags on tt.TagId equals tag.Id
                where ids.Contains(tt.TransactionId)
                select new { tt.TransactionId, tag.Name }
            ).ToListAsync(ct))
            .ToLookup(x => x.TransactionId, x => x.Name);

        return rows.Select(r => new TransactionItem(
                r.T.Id, r.T.BookedOn, r.T.Kind, r.T.AmountCents,
                r.T.AccountId, r.AccountName,
                r.T.CounterAccountId, r.CounterName,
                r.T.CategoryId, r.Category?.Name, r.Category?.Color, r.Category?.Icon,
                r.T.Payee, r.T.Note,
                tags[r.T.Id].Order(Names.Comparer).ToList()))
            .ToList();
    }

    internal static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
