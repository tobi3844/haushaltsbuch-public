namespace Haushalt.Core;

/// <summary>A date range with inclusive bounds on both ends.</summary>
public readonly record struct Period
{
    public Period(DateOnly from, DateOnly to)
    {
        if (from > to)
            throw new ArgumentException($"Period start {from:yyyy-MM-dd} is after its end {to:yyyy-MM-dd}.");
        From = from;
        To = to;
    }

    public DateOnly From { get; }
    public DateOnly To { get; }

    public static Period Month(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        return new Period(first, first.AddMonths(1).AddDays(-1));
    }

    public static Period MonthOf(DateOnly day) => Month(day.Year, day.Month);

    public static Period Year(int year) => new(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    public static Period Between(DateOnly from, DateOnly to) => new(from, to);

    public bool Contains(DateOnly day) => day >= From && day <= To;

    public Period PreviousMonth() => MonthOf(From.AddMonths(-1));

    public Period NextMonth() => MonthOf(From.AddMonths(1));

    public override string ToString() => $"{From:yyyy-MM-dd}..{To:yyyy-MM-dd}";
}
