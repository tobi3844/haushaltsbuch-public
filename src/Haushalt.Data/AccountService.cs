using System.Globalization;
using Haushalt.Core;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Data;

public sealed class AccountService(HaushaltDatabase database) : IAccountService
{
    internal const string DefaultAccountKey = "default_account_id";

    public async Task<IReadOnlyList<Account>> ListAsync(bool includeArchived = false, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => includeArchived || !a.IsArchived)
            .ToListAsync(ct);
        return accounts.OrderBy(a => a.SortOrder).ThenBy(a => a.Name, Names.Comparer).ToList();
    }

    public async Task<Account> GetAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        return await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct)
               ?? throw new NotFoundException("Konto", id);
    }

    public async Task<Account> CreateAsync(AccountInput input, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var existing = await db.Accounts.Select(a => a.Name).ToListAsync(ct);
        var name = Names.Require(input.Name, "Konto", existing);
        var maxSort = await db.Accounts.MaxAsync(a => (int?)a.SortOrder, ct) ?? -1;
        var now = database.UtcNow;
        var account = new Account
        {
            Name = name,
            Type = input.Type,
            OpeningBalanceCents = input.OpeningBalanceCents,
            SortOrder = maxSort + 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return account;
    }

    public async Task<Account> UpdateAsync(long id, AccountInput input, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var account = await Find(db, id, ct);
        var existing = await db.Accounts.Where(a => a.Id != id).Select(a => a.Name).ToListAsync(ct);
        account.Name = Names.Require(input.Name, "Konto", existing);
        account.Type = input.Type;
        account.OpeningBalanceCents = input.OpeningBalanceCents;
        account.UpdatedAt = database.UtcNow;
        await db.SaveChangesAsync(ct);
        return account;
    }

    public async Task SetArchivedAsync(long id, bool archived, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var account = await Find(db, id, ct);
        if (account.IsArchived == archived)
            return;
        account.IsArchived = archived;
        account.UpdatedAt = database.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task ReorderAsync(IReadOnlyList<long> orderedIds, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var accounts = await db.Accounts.ToListAsync(ct);
        Ordering.Apply(accounts, orderedIds, a => a.Id, a => a.SortOrder, (a, s) => a.SortOrder = s, "Konto", database.UtcNow,
            (a, t) => a.UpdatedAt = t);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var account = await Find(db, id, ct);
        // Soft-deleted rows still reference the account, so they count as well.
        if (await db.Transactions.AnyAsync(t => t.AccountId == id || t.CounterAccountId == id, ct))
            throw new ValidationFailedException($"Konto „{account.Name}“ hat Buchungen und kann nur archiviert werden.");

        db.Accounts.Remove(account);
        var setting = await db.Settings.SingleOrDefaultAsync(s => s.Key == DefaultAccountKey, ct);
        if (setting is not null && setting.Value == id.ToString(CultureInfo.InvariantCulture))
            db.Settings.Remove(setting);
        await db.SaveChangesAsync(ct);
    }

    public async Task<long?> GetDefaultAccountIdAsync(CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var setting = await db.Settings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == DefaultAccountKey, ct);
        if (setting is not null && long.TryParse(setting.Value, CultureInfo.InvariantCulture, out var id)
            && await db.Accounts.AnyAsync(a => a.Id == id && !a.IsArchived, ct))
            return id;

        var active = await db.Accounts.AsNoTracking().Where(a => !a.IsArchived).ToListAsync(ct);
        return active.OrderBy(a => a.SortOrder).ThenBy(a => a.Name, Names.Comparer).Select(a => (long?)a.Id).FirstOrDefault();
    }

    public async Task SetDefaultAccountAsync(long id, CancellationToken ct = default)
    {
        await using var db = database.CreateContext();
        var account = await Find(db, id, ct);
        if (account.IsArchived)
            throw new ValidationFailedException($"Konto „{account.Name}“ ist archiviert und kann nicht Standardkonto sein.");

        var value = id.ToString(CultureInfo.InvariantCulture);
        var setting = await db.Settings.SingleOrDefaultAsync(s => s.Key == DefaultAccountKey, ct);
        if (setting is null)
            db.Settings.Add(new Setting { Key = DefaultAccountKey, Value = value });
        else
            setting.Value = value;
        await db.SaveChangesAsync(ct);
    }

    private static async Task<Account> Find(HaushaltDbContext db, long id, CancellationToken ct) =>
        await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Konto", id);
}

internal static class Ordering
{
    /// <summary>
    /// Listed items get SortOrder 0..n-1 in the given order; the rest keep their relative order behind them.
    /// </summary>
    public static void Apply<T>(IReadOnlyList<T> items, IReadOnlyList<long> orderedIds, Func<T, long> id, Func<T, int> sort,
        Action<T, int> setSort, string entity, DateTime now, Action<T, DateTime> touch)
    {
        var byId = items.ToDictionary(id);
        if (orderedIds.Distinct().Count() != orderedIds.Count)
            throw new ValidationFailedException("Sortierung enthält eine Id mehrfach.");
        foreach (var missing in orderedIds.Where(i => !byId.ContainsKey(i)))
            throw new NotFoundException(entity, missing);

        var listed = orderedIds.Select(i => byId[i]);
        var rest = items.Where(i => !orderedIds.Contains(id(i))).OrderBy(sort).ThenBy(id);
        var position = 0;
        foreach (var item in listed.Concat(rest).ToList())
        {
            if (sort(item) != position)
            {
                setSort(item, position);
                touch(item, now);
            }

            position++;
        }
    }
}
