using System.Globalization;
using System.Text.RegularExpressions;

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
        // Range check before scaling: value * 100 would overflow decimal near decimal.MaxValue.
        if (value > long.MaxValue / 100m || value < long.MinValue / 100m)
        {
            cents = 0;
            return false;
        }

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

    // German input: "1.234,56", "1234,5", "12". A single dot followed by one or two digits
    // ("12.5") is read as decimal separator; with three digits ("1.234") as thousands separator.
    private static readonly Regex GroupedPattern = new(@"^\d{1,3}(\.\d{3})+(,\d{1,2})?$");
    private static readonly Regex PlainPattern = new(@"^\d+(,\d{1,2})?$");
    private static readonly Regex DotDecimalPattern = new(@"^\d+\.\d{1,2}$");

    /// <summary>
    /// Parses user input in German format into cents. Never rounds: more than two decimals,
    /// signs or other characters yield false. A trailing "€" is allowed.
    /// </summary>
    public static bool TryParse(string? text, out long cents)
    {
        cents = 0;
        if (text is null)
            return false;

        var s = text.Trim();
        if (s.EndsWith('€'))
            s = s[..^1].TrimEnd();

        string normalized;
        if (GroupedPattern.IsMatch(s) || PlainPattern.IsMatch(s))
            normalized = s.Replace(".", "").Replace(',', '.');
        else if (DotDecimalPattern.IsMatch(s))
            normalized = s;
        else
            return false;

        return decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
               && TryToCents(value, out cents);
    }

    /// <summary>
    /// Like <see cref="TryParse"/>, plus one optional leading minus ("-" or the typographic "−", U+2212),
    /// optionally followed by spaces. For values that may be negative, such as an opening balance.
    /// </summary>
    public static bool TryParseSigned(string? text, out long cents)
    {
        cents = 0;
        var s = text?.Trim() ?? "";
        var negative = s.StartsWith('-') || s.StartsWith('−');
        if (negative)
            s = s[1..].TrimStart();

        // TryParse rejects any further sign, so "--5" and "-+5" fail there.
        if (!TryParse(s, out var magnitude))
            return false;
        cents = negative ? -magnitude : magnitude;
        return true;
    }
}
