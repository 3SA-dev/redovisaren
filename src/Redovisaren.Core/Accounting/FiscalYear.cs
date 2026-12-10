namespace Redovisaren.Core.Accounting;

/// <summary>A räkenskapsperiod: the period that one set of books and one bokslut cover.</summary>
public sealed record FiscalYear
{
    /// <exception cref="ArgumentException">The period ends before it starts.</exception>
    public FiscalYear(DateOnly start, DateOnly end, bool isLocked = false)
    {
        if (end < start)
        {
            throw new ArgumentException("A fiscal year cannot end before it starts.", nameof(end));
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
}
