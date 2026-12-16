using System.Globalization;
using System.Text;

namespace Redovisaren.Core;

/// <summary>
/// An amount in euros, stored as a whole number of cents. Money never passes through
/// floating point (CLAUDE.md rule 6).
/// </summary>
public readonly record struct Money(long Cents)
{
    /// <summary>
    /// The Finnish-Swedish way to write numbers: a decimal comma, and a no-break space between
    /// thousands so that an amount never wraps.
    /// </summary>
    private static readonly NumberFormatInfo DisplayFormat = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = "\u00A0",
    };

    /// <summary>
    /// The largest amount <see cref="TryParse"/> reads, 999 999 999 999,99 €. It is far more than any
    /// amount in the books, and small enough that tens of thousands of such amounts add up without
    /// overflow, so that a sum of typed amounts never fails.
    /// </summary>
    private const long MaxParsedCents = 99_999_999_999_999;

    public static Money Zero => default;

    public bool IsZero => Cents == 0;

    public bool IsPositive => Cents > 0;

    public bool IsNegative => Cents < 0;

    /// <summary>Creates an amount from euros. The value may not have more than two decimals.</summary>
    /// <exception cref="ArgumentException">The value has more than two decimals.</exception>
    /// <exception cref="OverflowException">The value does not fit.</exception>
    public static Money FromEuros(decimal euros)
    {
        var cents = euros * 100m;
        if (cents != decimal.Truncate(cents))
        {
            throw new ArgumentException("An amount can have at most two decimals.", nameof(euros));
        }

        return new Money(decimal.ToInt64(cents));
    }

    public decimal ToEuros() => Cents / 100m;

    public Money Negate() => new(checked(-Cents));

    public Money Abs() => IsNegative ? Negate() : this;

    public static Money Sum(IEnumerable<Money> amounts)
    {
        ArgumentNullException.ThrowIfNull(amounts);
        var total = Zero;
        foreach (var amount in amounts)
        {
            total += amount;
        }

        return total;
    }

    public static Money operator +(Money left, Money right) => new(checked(left.Cents + right.Cents));

    public static Money operator -(Money left, Money right) => new(checked(left.Cents - right.Cents));

    public static Money operator -(Money value) => value.Negate();

    public static bool operator <(Money left, Money right) => left.Cents < right.Cents;

    public static bool operator >(Money left, Money right) => left.Cents > right.Cents;

    public static bool operator <=(Money left, Money right) => left.Cents <= right.Cents;

    public static bool operator >=(Money left, Money right) => left.Cents >= right.Cents;

    /// <summary>Formats the amount the Finnish-Swedish way, without the currency sign: "-1 234,56".</summary>
    public override string ToString() => ToEuros().ToString("N2", DisplayFormat);

    /// <summary>
    /// Reads an amount typed by a person, such as "1 234,56", "1234.5", "-12" or "12,00 €".
    /// Returns false for anything that is not an amount with at most two decimals, and for an
    /// amount larger than 999 999 999 999,99 € either way.
    /// </summary>
    public static bool TryParse(string? text, out Money amount)
    {
        amount = Zero;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = new StringBuilder(text.Length);
        foreach (var c in text.Trim())
        {
            // Spaces of any kind are thousands separators; a trailing euro sign is allowed.
            if (char.IsWhiteSpace(c))
            {
                continue;
            }

            cleaned.Append(c == '−' ? '-' : c);
        }

        var s = cleaned.ToString();
        if (s.EndsWith('€'))
        {
            s = s[..^1];
        }

        var negative = s.StartsWith('-');
        if (negative)
        {
            s = s[1..];
        }

        var separator = s.IndexOfAny([',', '.']);
        var wholePart = separator < 0 ? s : s[..separator];
        var fractionPart = separator < 0 ? string.Empty : s[(separator + 1)..];

        if (wholePart.Length == 0 || fractionPart.Length > 2
            || (separator >= 0 && fractionPart.Length == 0)
            || !wholePart.All(char.IsAsciiDigit) || !fractionPart.All(char.IsAsciiDigit))
        {
            return false;
        }

        try
        {
            var whole = long.Parse(wholePart, NumberStyles.None, CultureInfo.InvariantCulture);
            var fraction = fractionPart.Length == 0
                ? 0
                : long.Parse(fractionPart.PadRight(2, '0'), NumberStyles.None, CultureInfo.InvariantCulture);
            var cents = checked((whole * 100) + fraction);
            if (cents > MaxParsedCents)
            {
                return false;
            }

            amount = new Money(negative ? -cents : cents);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
