using Haushalt.Core;

namespace Haushalt.Core.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData("0.02", 2)]
    [InlineData("65.40", 6540)]
    [InlineData("2950", 295000)]
    [InlineData("1234.56", 123456)]
    public void Converts_decimal_to_cents_exactly(string value, long expected) =>
        Assert.Equal(expected, Money.ToCents(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Rejects_fractions_of_a_cent_instead_of_rounding()
    {
        Assert.False(Money.TryToCents(1.005m, out _));
        Assert.Throws<ArgumentException>(() => Money.ToCents(0.001m));
    }

    [Fact]
    public void Roundtrip_cents_to_decimal() =>
        Assert.Equal(12.80m, Money.FromCents(1280));

    [Fact]
    public void Formats_german() =>
        Assert.Equal("-12.345,67 €", Money.Format(-1_234_567));
}
