using Haushalt.Core;

namespace Haushalt.Core.Tests;

public class PeriodTests
{
    [Theory]
    [InlineData(2026, 1, 31)]
    [InlineData(2026, 2, 28)]
    [InlineData(2024, 2, 29)] // leap year
    [InlineData(2026, 4, 30)]
    [InlineData(2026, 12, 31)]
    public void Month_covers_first_to_last_day(int year, int month, int lastDay)
    {
        var period = Period.Month(year, month);
        Assert.Equal(new DateOnly(year, month, 1), period.From);
        Assert.Equal(new DateOnly(year, month, lastDay), period.To);
    }

    [Fact]
    public void Bounds_are_inclusive_and_neighbours_are_excluded()
    {
        var march = Period.Month(2026, 3);
        Assert.True(march.Contains(new DateOnly(2026, 3, 1)));
        Assert.True(march.Contains(new DateOnly(2026, 3, 31)));
        Assert.False(march.Contains(new DateOnly(2026, 2, 28)));
        Assert.False(march.Contains(new DateOnly(2026, 4, 1)));
    }

    [Fact]
    public void Month_navigation_crosses_year_boundaries()
    {
        Assert.Equal(Period.Month(2025, 12), Period.Month(2026, 1).PreviousMonth());
        Assert.Equal(Period.Month(2027, 1), Period.Month(2026, 12).NextMonth());
        Assert.Equal(Period.Month(2024, 2), Period.Month(2024, 3).PreviousMonth());
    }

    [Fact]
    public void Month_of_any_day_and_year()
    {
        Assert.Equal(Period.Month(2026, 10), Period.MonthOf(new DateOnly(2026, 10, 26)));
        var year = Period.Year(2024);
        Assert.Equal(new DateOnly(2024, 1, 1), year.From);
        Assert.Equal(new DateOnly(2024, 12, 31), year.To);
    }

    [Fact]
    public void Reversed_bounds_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => Period.Between(new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 31)));
        var single = Period.Between(new DateOnly(2026, 1, 31), new DateOnly(2026, 1, 31));
        Assert.True(single.Contains(new DateOnly(2026, 1, 31)));
    }
}
