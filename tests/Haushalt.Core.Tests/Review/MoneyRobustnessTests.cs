using Haushalt.Core;

namespace Haushalt.Core.Tests.Review;

// Review tests (agent C). Probes edges the implementation tests do not cover.
public class MoneyRobustnessTests
{
    // TryParse backs the free-text search field, so arbitrary user input reaches it.
    [Theory]
    [InlineData("999999999999999999999999999")]        // 27 digits: value * 100 exceeds decimal.MaxValue
    [InlineData("79228162514264337593543950335")]      // decimal.MaxValue
    [InlineData("99999999999999999999")]               // fits decimal, exceeds long cents
    public void TryParse_returns_false_instead_of_throwing_on_overlong_input(string text)
    {
        var ok = Money.TryParse(text, out var cents);

        Assert.False(ok);
        Assert.Equal(0, cents);
    }

    [Fact]
    public void TryToCents_returns_false_instead_of_throwing_on_overflow()
    {
        Assert.False(Money.TryToCents(decimal.MaxValue, out _));
        Assert.False(Money.TryToCents(decimal.MinValue, out _));
    }
}
