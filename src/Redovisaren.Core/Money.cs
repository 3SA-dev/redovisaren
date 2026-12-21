namespace Redovisaren.Core;

/// <summary>
/// An amount in euros, stored as a whole number of cents. Money never passes through
/// floating point (CLAUDE.md rule 6).
/// </summary>
public readonly record struct Money(long Cents)
{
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
    public override string ToString() => NumberText.Format(ToEuros(), "N2");

    /// <summary>
    /// Reads an amount typed by a person, such as "1 234,56", "1234.5", "-12" or "12,00 €": a number as
    /// <see cref="NumberText.TryParse"/> reads it, with or without a euro sign after it.
    /// </summary>
    public static bool TryParse(string? text, out Money amount)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        var read = NumberText.TryParse(trimmed.EndsWith('€') ? trimmed[..^1] : trimmed, out var euros);
        amount = read ? FromEuros(euros) : Zero;
        return read;
    }
}
