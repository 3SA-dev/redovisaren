namespace Redovisaren.Core.Vat;

/// <summary>The kinds of VAT rate in Finland. The percentage of each kind changes over time.</summary>
public enum VatRateKind
{
    /// <summary>Allmän skattesats.</summary>
    General,

    /// <summary>Nedsatt skattesats, for example food and restaurant services.</summary>
    Reduced,

    /// <summary>Den lägsta skattesatsen, for example newspapers and magazines.</summary>
    Lowest,
}

/// <summary>A VAT percentage of one kind, valid between two dates (both included).</summary>
public sealed record VatRate(VatRateKind Kind, decimal Percent, DateOnly ValidFrom, DateOnly? ValidTo)
{
    public bool IsValidOn(DateOnly date) => IsValidBetween(date, date);

    /// <summary>Whether the rate applies on some day from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public bool IsValidBetween(DateOnly start, DateOnly end) => ValidFrom <= end && (ValidTo is null || ValidTo >= start);
}

/// <summary>
/// VAT percentages with the dates they apply, so that every entry is computed with the rate
/// that applied on its date (CLAUDE.md rule 12).
/// </summary>
public sealed class VatRateTable
{
    private readonly VatRate[] _rates;

    /// <exception cref="ArgumentException">
    /// A rate ends before it starts, two rates of the same kind overlap in time, or two kinds have the same percentage.
    /// </exception>
    public VatRateTable(IEnumerable<VatRate> rates)
    {
        ArgumentNullException.ThrowIfNull(rates);
        _rates = [.. rates];
        if (_rates.Any(r => r.ValidTo < r.ValidFrom))
        {
            throw new ArgumentException("A VAT rate cannot end before it starts.", nameof(rates));
        }

        foreach (var group in _rates.GroupBy(r => r.Kind))
        {
            var ordered = group.OrderBy(r => r.ValidFrom).ToArray();
            for (var i = 1; i < ordered.Length; i++)
            {
                var previous = ordered[i - 1];
                if (previous.ValidTo is null || previous.ValidTo >= ordered[i].ValidFrom)
                {
                    throw new ArgumentException($"Two {group.Key} VAT rates overlap.", nameof(rates));
                }
            }
        }

        // A booked line keeps only its percentage, which must tell the kind of rate (see TryGetKind). If two kinds ever get
        // the same percentage, the lines must keep their kind instead, and the file format must change with them.
        if (_rates.GroupBy(r => r.Percent).Any(group => group.Select(r => r.Kind).Distinct().Count() > 1))
        {
            throw new ArgumentException("Two kinds of VAT rate have the same percentage.", nameof(rates));
        }
    }

    /// <summary>
    /// Finnish VAT rates from 1.1.2024. Earlier dates are not supported.
    /// Source: vero.fi, "Arvonlisäveroprosentit" (page updated 1.1.2026), checked 9.12.2026.
    /// See docs/regler.md.
    /// </summary>
    public static VatRateTable Finland { get; } = new(
    [
        new(VatRateKind.General, 24m, new(2024, 1, 1), new(2024, 8, 31)),
        new(VatRateKind.General, 25.5m, new(2024, 9, 1), null),
        new(VatRateKind.Reduced, 14m, new(2024, 1, 1), new(2025, 12, 31)),
        new(VatRateKind.Reduced, 13.5m, new(2026, 1, 1), null),
        new(VatRateKind.Lowest, 10m, new(2024, 1, 1), null),
    ]);

    /// <summary>Finds the percentage of a kind on a date. False when the table has no rate for that date.</summary>
    public bool TryGetPercent(VatRateKind kind, DateOnly date, out decimal percent)
    {
        foreach (var rate in _rates)
        {
            if (rate.Kind == kind && rate.IsValidOn(date))
            {
                percent = rate.Percent;
                return true;
            }
        }

        percent = 0m;
        return false;
    }

    /// <summary>
    /// Finds the kind of rate that has or had a percentage, for example <see cref="VatRateKind.General"/> for both 24 %
    /// and 25,5 %. The VAT return has a field for each kind, and a booked line keeps only its percentage. False when no
    /// kind has had the percentage.
    /// </summary>
    public bool TryGetKind(decimal percent, out VatRateKind kind)
    {
        var rate = _rates.FirstOrDefault(r => r.Percent == percent);
        kind = rate?.Kind ?? default;
        return rate is not null;
    }

    /// <summary>The percentages of a kind that apply on some day from <paramref name="start"/> to <paramref name="end"/>, oldest first.</summary>
    public IReadOnlyList<decimal> PercentsBetween(VatRateKind kind, DateOnly start, DateOnly end) =>
    [
        .. _rates
            .Where(r => r.Kind == kind && r.IsValidBetween(start, end))
            .OrderBy(r => r.ValidFrom)
            .Select(r => r.Percent),
    ];
}
