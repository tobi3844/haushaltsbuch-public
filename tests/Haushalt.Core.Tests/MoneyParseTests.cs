using Haushalt.Core;

namespace Haushalt.Core.Tests;

public class MoneyParseTests
{
    [Theory]
    [InlineData("12", 1200)]
    [InlineData("12,5", 1250)]
    [InlineData("12,50", 1250)]
    [InlineData("0,02", 2)]
    [InlineData("1.234,56", 123456)]
    [InlineData("1.234.567,89", 123456789)]
    [InlineData("1.234", 123400)]
    [InlineData("12.5", 1250)]
    [InlineData("12.50", 1250)]
    [InlineData(" 43,21 ", 4321)]
    [InlineData("43,21 €", 4321)]
    [InlineData("0", 0)]
    public void Parses_german_input_exactly(string text, long expected)
    {
        Assert.True(Money.TryParse(text, out var cents));
        Assert.Equal(expected, cents);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12,345")] // three decimals: rejected, never rounded
    [InlineData("1,005")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("12,")]
    [InlineData(",5")]
    [InlineData("1.23.4")]
    [InlineData("12,34,56")]
    [InlineData("1.234.5")]
    [InlineData("abc")]
    [InlineData("1e3")]
    [InlineData("99999999999999999999999")] // beyond long
    public void Rejects_ambiguous_or_imprecise_input(string? text)
    {
        Assert.False(Money.TryParse(text, out var cents));
        Assert.Equal(0, cents);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(123456)]
    [InlineData(100)]
    public void Formatted_value_parses_back(long cents)
    {
        Assert.True(Money.TryParse(Money.Format(cents), out var parsed));
        Assert.Equal(cents, parsed);
    }
}

public class MoneyParseSignedTests
{
    [Theory]
    [InlineData("12,50", 1250)]
    [InlineData("-12,50", -1250)]
    [InlineData("−12,50", -1250)] // typographic minus U+2212
    [InlineData("- 12,50", -1250)]
    [InlineData("  -1.234,56 € ", -123456)]
    [InlineData("-12.5", -1250)]
    [InlineData("-0", 0)]
    [InlineData("0", 0)]
    public void Parses_an_optional_leading_minus(string text, long expected)
    {
        Assert.True(Money.TryParseSigned(text, out var cents));
        Assert.Equal(expected, cents);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData("−")]
    [InlineData("--5")]
    [InlineData("-−5")]
    [InlineData("+5")]
    [InlineData("-+5")]
    [InlineData("5-")]
    [InlineData("-12,345")] // never rounded
    [InlineData("-abc")]
    public void Rejects_everything_else(string? text)
    {
        Assert.False(Money.TryParseSigned(text, out var cents));
        Assert.Equal(0, cents);
    }

    [Theory]
    [InlineData(-1_985_651)]
    [InlineData(-1)]
    [InlineData(123456)]
    public void Formatted_value_parses_back(long cents)
    {
        Assert.True(Money.TryParseSigned(Money.Format(cents), out var parsed));
        Assert.Equal(cents, parsed);
    }
}
