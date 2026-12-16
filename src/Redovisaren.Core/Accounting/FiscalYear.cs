namespace Redovisaren.Core.Accounting;

/// <summary>Why a fiscal year cannot be made. The user interface turns these into Swedish text.</summary>
public enum FiscalYearErrorKind
{
    EndsBeforeStart,

    /// <summary>Longer than <see cref="FiscalYear.MaxMonths"/> months, which the Bookkeeping Act does not allow.</summary>
    TooLong,
}

/// <summary>A räkenskapsperiod: the period that one set of books and one bokslut cover.</summary>
public sealed record FiscalYear
{
    /// <summary>
    /// The longest a fiscal year may be. It is normally 12 months, and longer or shorter only when
    /// the business starts or ends (docs/regler.md, Bokföring).
    /// </summary>
    public const int MaxMonths = 18;

    /// <exception cref="ArgumentException">The dates break a rule in <see cref="Check"/>.</exception>
    public FiscalYear(DateOnly start, DateOnly end, bool isLocked = false)
    {
        if (Check(start, end) is { } error)
        {
            throw new ArgumentException($"The fiscal year cannot be made: {error}.", nameof(end));
        }

        Start = start;
        End = end;
        IsLocked = isLocked;
    }

    public DateOnly Start { get; }

    public DateOnly End { get; }

    /// <summary>A locked period accepts no new vouchers (CLAUDE.md rule 9).</summary>
    public bool IsLocked { get; init; }

    public bool Contains(DateOnly date) => date >= Start && date <= End;

    /// <summary>What is wrong with a fiscal year from <paramref name="start"/> to <paramref name="end"/>, or null.</summary>
    public static FiscalYearErrorKind? Check(DateOnly start, DateOnly end)
    {
        if (end < start)
        {
            return FiscalYearErrorKind.EndsBeforeStart;
        }

        // Close to the end of the calendar there is no day MaxMonths after the start, so no end can be that late.
        if (start > DateOnly.MaxValue.AddMonths(-MaxMonths))
        {
            return null;
        }

        return end >= start.AddMonths(MaxMonths) ? FiscalYearErrorKind.TooLong : null;
    }
}
