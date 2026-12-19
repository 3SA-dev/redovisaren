using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>Why a report cannot show a period. The user interface turns these into Swedish text.</summary>
public enum ReportPeriodErrorKind
{
    EndsBeforeStart,

    /// <summary>A day of the period is outside the fiscal year, and a report has only the books of that year.</summary>
    OutsideFiscalYear,
}

/// <summary>
/// The days that a report shows: the whole fiscal year, or a part of it, such as a month to compare with a bank
/// statement. A report has only the books of one fiscal year, so the period lies within that year.
/// </summary>
public sealed record ReportPeriod
{
    /// <exception cref="ArgumentException">The dates break a rule in <see cref="Check"/>.</exception>
    public ReportPeriod(FiscalYear year, DateOnly start, DateOnly end)
    {
        if (Check(year, start, end) is { } error)
        {
            throw new ArgumentException($"The period cannot be shown: {error}.", nameof(end));
        }

        Start = start;
        End = end;
    }

    public DateOnly Start { get; }

    public DateOnly End { get; }

    public static ReportPeriod WholeYear(FiscalYear year)
    {
        ArgumentNullException.ThrowIfNull(year);
        return new ReportPeriod(year, year.Start, year.End);
    }

    public bool Contains(DateOnly date) => date >= Start && date <= End;

    /// <summary>Whether the period lies within a fiscal year, so that the year's books can show it.</summary>
    public bool IsWithin(FiscalYear year) => Check(year, Start, End) is null;

    /// <summary>What is wrong with showing the days from <paramref name="start"/> to <paramref name="end"/> from the books of a fiscal year, or null.</summary>
    public static ReportPeriodErrorKind? Check(FiscalYear year, DateOnly start, DateOnly end)
    {
        ArgumentNullException.ThrowIfNull(year);
        if (end < start)
        {
            return ReportPeriodErrorKind.EndsBeforeStart;
        }

        return year.Contains(start) && year.Contains(end) ? null : ReportPeriodErrorKind.OutsideFiscalYear;
    }
}
