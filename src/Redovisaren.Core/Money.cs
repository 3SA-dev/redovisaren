using System.Globalization;
using System.Text;

namespace Redovisaren.Core;

/// <summary>
/// An amount in euros, stored as a whole number of cents. Money never passes through
/// floating point (CLAUDE.md rule 6).
/// </summary>
public readonly record struct Money(long Cents) : IComparable<Money>
{
    private const char NoBreakSpace = ' ';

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

    public static Money Add(Money left, Money right) => new(checked(left.Cents + right.Cents));

    public static Money Subtract(Money left, Money right) => new(checked(left.Cents - right.Cents));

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

    public static Money operator +(Money left, Money right) => Add(left, right);

    public static Money operator -(Money left, Money right) => Subtract(left, right);

    public static Money operator -(Money value) => value.Negate();

    public static bool operator <(Money left, Money right) => left.Cents < right.Cents;

    public static bool operator >(Money left, Money right) => left.Cents > right.Cents;

    public static bool operator <=(Money left, Money right) => left.Cents <= right.Cents;

    public static bool operator >=(Money left, Money right) => left.Cents >= right.Cents;

    public int CompareTo(Money other) => Cents.CompareTo(other.Cents);

    /// <summary>
    /// Formats the amount the Finnish-Swedish way, without the currency sign: "-1 234,56".
    /// The thousands separator is a no-break space so that an amount never wraps.
    /// </summary>
    public override string ToString()
    {
        var negative = Cents < 0;
        var magnitude = negative ? (ulong)(-(Cents + 1)) + 1 : (ulong)Cents;
        var euros = (magnitude / 100).ToString(CultureInfo.InvariantCulture);
        var cents = (magnitude % 100).ToString("00", CultureInfo.InvariantCulture);

        var builder = new StringBuilder(euros.Length + 8);
        if (negative)
        {
            builder.Append('-');
        }

        for (var i = 0; i < euros.Length; i++)
        {
            if (i > 0 && (euros.Length - i) % 3 == 0)
            {
                builder.Append(NoBreakSpace);
            }

            builder.Append(euros[i]);
        }

        return builder.Append(',').Append(cents).ToString();
    }

    /// <summary>
    /// Reads an amount typed by a person, such as "1 234,56", "1234.5", "-12" or "12,00 €".
    /// Returns false for anything that is not an amount with at most two decimals.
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
            if (char.IsWhiteSpace(c) || c == ' ')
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
            amount = new Money(negative ? -cents : cents);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
