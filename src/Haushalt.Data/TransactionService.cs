using Haushalt.Core;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

public sealed class TransactionService(HaushaltDatabase database) : ITransactionService
{
    public async Task<TransactionItem> GetAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var items = await TransactionQueries.ToItemsAsync(db, TransactionQueries.Live(db).Where(t => t.Id == id), ct);
        return items.SingleOrDefault() ?? throw new NotFoundException("Buchung", id);
    }

    public async Task<IReadOnlyList<TransactionItem>> QueryAsync(TransactionFilter filter, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var query = TransactionQueries.Newest(TransactionQueries.Filter(db, filter));
        if (filter.Skip > 0)
            query = query.Skip(filter.Skip);
        if (filter.Take is { } take)
            query = query.Take(take);

        var items = await TransactionQueries.ToItemsAsync(db, query, ct);
        // The joins do not guarantee the order, so restore it.
        return items.OrderByDescending(i => i.BookedOn).ThenByDescending(i => i.Id).ToList();
    }

    public async Task<int> CountAsync(TransactionFilter filter, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        return await TransactionQueries.Filter(db, filter).CountAsync(ct);
    }

    public async Task<TransactionItem> CreateAsync(TransactionInput input, CancellationToken ct = default)
    {
        long id;
        await using (var db = database.CreateContext())
        {
            await using var dbTx = await db.Database.BeginTransactionAsync(ct);
            var now = database.UtcNow;
            var transaction = new Transaction { CreatedAt = now };
            Apply(transaction, input, now);
            await ValidateAsync(db, transaction, previous: null, ct);
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync(ct);
            await SetTagsAsync(db, transaction.Id, input.Tags, ct);
            await dbTx.CommitAsync(ct);
            id = transaction.Id;
        }

        return await GetAsync(id, ct);
    }

    public async Task<TransactionItem> UpdateAsync(long id, TransactionInput input, CancellationToken ct = default)
    {
        await using (var db = database.CreateContext())
        {
            await using var dbTx = await db.Database.BeginTransactionAsync(ct);
            var transaction = await FindLive(db, id, ct);
            var previous = (transaction.AccountId, transaction.CounterAccountId, transaction.CategoryId);
            Apply(transaction, input, database.UtcNow);
            await ValidateAsync(db, transaction, previous, ct);
            await db.SaveChangesAsync(ct);
            await SetTagsAsync(db, id, input.Tags, ct);
            await dbTx.CommitAsync(ct);
        }

        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var transaction = await FindLive(db, id, ct);
        var now = database.UtcNow;
        transaction.DeletedAt = now;
        transaction.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
    }

    public async Task UndeleteAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var transaction = await db.Transactions.SingleOrDefaultAsync(t => t.Id == id, ct)
                          ?? throw new NotFoundException("Buchung", id);
        if (transaction.DeletedAt is null)
            return;
        transaction.DeletedAt = null;
        transaction.UpdatedAt = database.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TagUsage>> ListTagsAsync(CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var counts = await (
                from tt in db.TransactionTags
                join t in TransactionQueries.Live(db) on tt.TransactionId equals t.Id
                group tt by tt.TagId into g
                select new { TagId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TagId, x => x.Count, ct);
        var tags = await db.Tags.AsNoTracking().ToListAsync(ct);
        return tags
            .Select(t => new TagUsage(t.Name, counts.GetValueOrDefault(t.Id)))
            .OrderByDescending(t => t.UseCount)
            .ThenBy(t => t.Name, Names.Comparer)
            .ToList();
    }

    public async Task<IReadOnlyList<string>> SuggestPayeesAsync(string prefix, int max = 10, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var pattern = TransactionQueries.EscapeLike(prefix.Trim()) + "%";
        return await TransactionQueries.Live(db)
            .Where(t => t.Payee != null && EF.Functions.Like(t.Payee, pattern, "\\"))
            .GroupBy(t => t.Payee!)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Select(g => g.Key)
            .Take(max)
            .ToListAsync(ct);
    }

    private static void Apply(Transaction transaction, TransactionInput input, DateTime now)
    {
        transaction.Kind = input.Kind;
        transaction.BookedOn = input.BookedOn;
        transaction.AmountCents = input.AmountCents;
        transaction.AccountId = input.AccountId;
        transaction.CounterAccountId = input.CounterAccountId;
        transaction.CategoryId = input.CategoryId;
        transaction.Payee = Names.Verbatim(input.Payee);
        transaction.Note = Names.Verbatim(input.Note);
        transaction.UpdatedAt = now;
    }

    /// <param name="previous">References before an update; archived accounts/categories may stay assigned.</param>
    private static async Task ValidateAsync(HaushaltDbContext db, Transaction t,
        (long AccountId, long? CounterAccountId, long? CategoryId)? previous, CancellationToken ct)
    {
        var errors = new List<string>();

        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == t.AccountId, ct);
        if (account is null)
            errors.Add($"Konto {t.AccountId} existiert nicht.");
        else if (account.IsArchived && previous?.AccountId != t.AccountId)
            errors.Add($"Konto „{account.Name}“ ist archiviert.");

        if (t.CounterAccountId is { } counterId)
        {
            var counter = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == counterId, ct);
            if (counter is null)
                errors.Add($"Gegenkonto {counterId} existiert nicht.");
            else if (counter.IsArchived && previous?.CounterAccountId != counterId)
                errors.Add($"Gegenkonto „{counter.Name}“ ist archiviert.");
        }

        CategoryKind? categoryKind = null;
        if (t.CategoryId is { } categoryId)
        {
            var category = await db.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == categoryId, ct);
            if (category is null)
                errors.Add($"Kategorie {categoryId} existiert nicht.");
            else
            {
                categoryKind = category.Kind;
                if (category.IsArchived && previous?.CategoryId != categoryId)
                    errors.Add($"Kategorie „{category.Name}“ ist archiviert.");
            }
        }
        else if (t.Kind != TransactionKind.Transfer)
        {
            errors.Add("Einnahme/Ausgabe braucht eine Kategorie.");
        }

        errors.AddRange(TransactionValidator.Validate(t, categoryKind));
        if (errors.Count > 0)
            throw new ValidationFailedException(errors);
    }

    private static async Task SetTagsAsync(HaushaltDbContext db, long transactionId, IReadOnlyList<string>? tagNames, CancellationToken ct)
    {
        var wantedIds = new HashSet<long>();
        var allTags = await db.Tags.ToListAsync(ct);
        foreach (var name in Names.NormalizeTags(tagNames))
        {
            var tag = allTags.FirstOrDefault(t => Names.Comparer.Equals(t.Name, name));
            if (tag is null)
            {
                tag = new Tag { Name = name };
                db.Tags.Add(tag);
                allTags.Add(tag);
                await db.SaveChangesAsync(ct);
            }

            wantedIds.Add(tag.Id);
        }

        var current = await db.TransactionTags.Where(tt => tt.TransactionId == transactionId).ToListAsync(ct);
        db.TransactionTags.RemoveRange(current.Where(tt => !wantedIds.Contains(tt.TagId)));
        foreach (var tagId in wantedIds.Where(id => current.All(tt => tt.TagId != id)))
            db.TransactionTags.Add(new TransactionTag { TransactionId = transactionId, TagId = tagId });

        await db.SaveChangesAsync(ct);
    }

    private static async Task<Transaction> FindLive(HaushaltDbContext db, long id, CancellationToken ct) =>
        await db.Transactions.SingleOrDefaultAsync(t => t.Id == id && t.DeletedAt == null, ct)
        ?? throw new NotFoundException("Buchung", id);
}
