using System.Globalization;
using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Tests;

public class FiscalYearTests
{
    [Theory]
    [InlineData("2026-01-01", "2026-12-31", null)]
    [InlineData("2024-07-01", "2025-12-31", null)]
    [InlineData("2024-07-01", "2026-01-01", FiscalYearErrorKind.TooLong)]
    [InlineData("2026-01-01", "2025-12-31", FiscalYearErrorKind.EndsBeforeStart)]
    [InlineData("9998-06-30", "9999-12-31", FiscalYearErrorKind.TooLong)]
    [InlineData("9998-07-01", "9999-12-31", null)]
    public void AFiscalYearEndsAfterItStartsAndLastsAtMostEighteenMonths(string start, string end, FiscalYearErrorKind? expected)
    {
        Assert.Equal(expected, FiscalYear.Check(Date(start), Date(end)));
    }

    [Fact]
    public void AFiscalYearThatFailsTheCheckCannotBeMade()
    {
        Assert.Throws<ArgumentException>(() => new FiscalYear(Date("2024-07-01"), Date("2026-01-01")));
    }

    private static DateOnly Date(string isoDate) => DateOnly.Parse(isoDate, CultureInfo.InvariantCulture);
}
