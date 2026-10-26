using Haushalt.Core;
using Haushalt.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Haushalt.Import.Tests;

/// <summary>Database-level safety nets behind the domain invariants.</summary>
public class SchemaTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"haushalt-schema-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    private HaushaltDbContext MigratedDb()
    {
        var db = HaushaltDbContext.Open(_path);
        db.Database.Migrate();
        return db;
    }

    private static Account NewAccount(HaushaltDbContext db)
    {
        var account = new Account { Name = "Giro", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        db.Accounts.Add(account);
        db.SaveChanges();
        return account;
    }

    private static Transaction Expense(long accountId, long cents, string? externalId = null) => new()
    {
        BookedOn = new DateOnly(2025, 1, 1), Kind = TransactionKind.Expense, AmountCents = cents,
        AccountId = accountId, ExternalId = externalId, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
    };

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Invariant1_check_constraint_rejects_non_positive_amounts(long cents)
    {
        using var db = MigratedDb();
        var account = NewAccount(db);
        db.Transactions.Add(Expense(account.Id, cents));

        var ex = Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        Assert.Contains("CHECK", ex.InnerException!.Message);
    }

    [Fact]
    public void External_id_is_unique()
    {
        using var db = MigratedDb();
        var account = NewAccount(db);
        db.Transactions.Add(Expense(account.Id, 100, "xlsx:expense:abc:1"));
        db.SaveChanges();
        db.Transactions.Add(Expense(account.Id, 100, "xlsx:expense:abc:1"));

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Enums_dates_and_utc_timestamps_round_trip()
    {
        var created = new DateTime(2026, 10, 26, 14, 0, 0, DateTimeKind.Utc);
        using (var db = MigratedDb())
        {
            var account = NewAccount(db);
            var tx = Expense(account.Id, 4321);
            tx.CreatedAt = created;
            db.Transactions.Add(tx);
            db.SaveChanges();
        }

        using (var db = HaushaltDbContext.Open(_path))
        {
            var tx = db.Transactions.Single();
            Assert.Equal(TransactionKind.Expense, tx.Kind);
            Assert.Equal(new DateOnly(2025, 1, 1), tx.BookedOn);
            Assert.Equal(created, tx.CreatedAt);
            Assert.Equal(DateTimeKind.Utc, tx.CreatedAt.Kind);
        }

        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT kind, booked_on, amount_cents FROM transactions";
        using var reader = cmd.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("expense", reader.GetString(0));
        Assert.Equal("2025-01-01", reader.GetString(1));
        Assert.Equal(4321, reader.GetInt64(2));
    }
}
