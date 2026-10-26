using System.Text;
using Haushalt.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Haushalt.Data;

/// <summary>
/// EF Core mapping of the schema in docs/briefing.md section 3.
/// Every schema change must be a migration (no EnsureCreated).
/// </summary>
public class HaushaltDbContext(DbContextOptions<HaushaltDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<TransactionTag> TransactionTags => Set<TransactionTag>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<RecurringRule> RecurringRules => Set<RecurringRule>();
    public DbSet<Setting> Settings => Set<Setting>();

    public static HaushaltDbContext Open(string databasePath) =>
        new(new DbContextOptionsBuilder<HaushaltDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options);

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Enums are stored as lower-case text ("expense", "bank", ...).
        builder.Properties<TransactionKind>().HaveConversion<LowerCaseEnumConverter<TransactionKind>>();
        builder.Properties<CategoryKind>().HaveConversion<LowerCaseEnumConverter<CategoryKind>>();
        builder.Properties<AccountType>().HaveConversion<LowerCaseEnumConverter<AccountType>>();
        builder.Properties<BudgetPeriod>().HaveConversion<LowerCaseEnumConverter<BudgetPeriod>>();
        builder.Properties<IntervalUnit>().HaveConversion<LowerCaseEnumConverter<IntervalUnit>>();
        builder.Properties<RecurringMode>().HaveConversion<LowerCaseEnumConverter<RecurringMode>>();

        // Technical timestamps are UTC; SQLite stores them as text without a kind.
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Account>(e =>
        {
            e.ToTable("accounts");
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.Currency).HasDefaultValue("EUR");
        });

        b.Entity<Category>(e =>
        {
            e.ToTable("categories");
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Transaction>(e =>
        {
            e.ToTable("transactions", t => t.HasCheckConstraint("ck_tx_amount_positive", "amount_cents > 0"));
            e.Ignore(x => x.IsDeleted);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.CounterAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.BookedOn).HasDatabaseName("ix_tx_booked_on");
            e.HasIndex(x => new { x.AccountId, x.BookedOn }).HasDatabaseName("ix_tx_account");
            e.HasIndex(x => new { x.CategoryId, x.BookedOn }).HasDatabaseName("ix_tx_category");
            e.HasIndex(x => x.ExternalId).IsUnique().HasFilter("external_id IS NOT NULL").HasDatabaseName("ux_tx_ext");
        });

        b.Entity<Tag>(e =>
        {
            e.ToTable("tags");
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<TransactionTag>(e =>
        {
            e.ToTable("transaction_tags");
            e.HasKey(x => new { x.TransactionId, x.TagId });
            e.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tag>().WithMany().HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Budget>(e =>
        {
            e.ToTable("budgets");
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<RecurringRule>(e =>
        {
            e.ToTable("recurring_rules");
            e.Property(x => x.IntervalCount).HasDefaultValue(1);
        });

        b.Entity<Setting>(e =>
        {
            e.ToTable("settings");
            e.HasKey(x => x.Key);
        });

        ApplySnakeCaseNames(b);
    }

    private static void ApplySnakeCaseNames(ModelBuilder b)
    {
        foreach (var entity in b.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
                property.SetColumnName(ToSnakeCase(property.Name));
            foreach (var key in entity.GetKeys())
                key.SetName($"pk_{entity.GetTableName()}" + (key.IsPrimaryKey() ? "" : "_" + string.Join("_", key.Properties.Select(p => ToSnakeCase(p.Name)))));
            foreach (var fk in entity.GetForeignKeys())
                fk.SetConstraintName($"fk_{entity.GetTableName()}_{string.Join("_", fk.Properties.Select(p => ToSnakeCase(p.Name)))}");
            foreach (var index in entity.GetIndexes().Where(i => i.GetDatabaseName() is { } n && n.StartsWith("IX_")))
                index.SetDatabaseName($"ix_{entity.GetTableName()}_{string.Join("_", index.Properties.Select(p => ToSnakeCase(p.Name)))}");
        }
    }

    internal static string ToSnakeCase(string name)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
                sb.Append('_');
            sb.Append(char.ToLowerInvariant(name[i]));
        }

        return sb.ToString();
    }

    private sealed class LowerCaseEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
        v => v.ToString().ToLowerInvariant(),
        v => Enum.Parse<TEnum>(v, true))
        where TEnum : struct, Enum;

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
