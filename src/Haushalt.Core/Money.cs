using System.Globalization;

namespace Haushalt.Core;

/// <summary>
/// Conversion between cents (internal, <see cref="long"/>) and <see cref="decimal"/> (UI, export).
/// Never rounds: a value that is not a whole number of cents is rejected.
/// </summary>
public static class Money
{
    public static decimal FromCents(long cents) => cents / 100m;

    public static bool TryToCents(decimal value, out long cents)
    {
        var scaled = value * 100m;
        if (scaled != decimal.Truncate(scaled) || scaled > long.MaxValue || scaled < long.MinValue)
        {
            cents = 0;
            return false;
        }

        cents = (long)scaled;
        return true;
    }

    public static long ToCents(decimal value) =>
        TryToCents(value, out var cents)
            ? cents
            : throw new ArgumentException($"{value.ToString(CultureInfo.InvariantCulture)} is not a whole number of cents.", nameof(value));

    public static string Format(long cents) =>
        FromCents(cents).ToString("#,##0.00 €", CultureInfo.GetCultureInfo("de-DE"));
}
