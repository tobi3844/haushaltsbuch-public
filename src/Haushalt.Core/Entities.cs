namespace Haushalt.Core;

// Plain entities matching the schema in docs/briefing.md section 3.
// Amounts are cents (E3), booking dates are DateOnly (E4), timestamps are UTC.

public class Account
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public AccountType Type { get; set; } = AccountType.Other;
    public string Currency { get; set; } = "EUR";
    public long OpeningBalanceCents { get; set; }
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Category
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public required string Name { get; set; }
    public CategoryKind Kind { get; set; }
    public string? Color { get; set; }
    public string? Icon { get; set; }
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Transaction
{
    public long Id { get; set; }
    public DateOnly BookedOn { get; set; }
    public TransactionKind Kind { get; set; }
    public long AmountCents { get; set; }
    public long AccountId { get; set; }
    public long? CounterAccountId { get; set; }
    public long? CategoryId { get; set; }
    public string? Payee { get; set; }
    public string? Note { get; set; }
    public string? ExternalId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public bool IsDeleted => DeletedAt is not null;
}

public class Tag
{
    public long Id { get; set; }
    public required string Name { get; set; }
}

public class TransactionTag
{
    public long TransactionId { get; set; }
    public long TagId { get; set; }
}

public enum BudgetPeriod
{
    Weekly,
    Monthly,
    Yearly,
}

public class Budget
{
    public long Id { get; set; }
    public long? CategoryId { get; set; }
    public BudgetPeriod Period { get; set; }
    public long AmountCents { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public bool Rollover { get; set; }
}

public enum IntervalUnit
{
    Day,
    Week,
    Month,
    Year,
}

public enum RecurringMode
{
    Reminder,
    Autopost,
}

public class RecurringRule
{
    public long Id { get; set; }
    public required string TemplateJson { get; set; }
    public IntervalUnit IntervalUnit { get; set; }
    public int IntervalCount { get; set; } = 1;
    public DateOnly NextDueOn { get; set; }
    public DateOnly? EndOn { get; set; }
    public RecurringMode Mode { get; set; }
}

public class Setting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}
