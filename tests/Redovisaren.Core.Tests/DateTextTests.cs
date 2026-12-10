namespace Redovisaren.Core.Tests;

public class DateTextTests
{
    [Theory]
    [InlineData("1.1.2026", 2026, 1, 1)]
    [InlineData("01.01.2026", 2026, 1, 1)]
    [InlineData(" 10.12.2026 ", 2026, 12, 10)]
    public void ReadsDatesAsPeopleTypeThem(string text, int year, int month, int day)
    {
        Assert.True(DateText.TryParse(text, out var date));
        Assert.Equal(new DateOnly(year, month, day), date);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-12-10")]
    [InlineData("10.12.26")]
    [InlineData("31.2.2026")]
    [InlineData("10/12/2026")]
    [InlineData("10.12.2026.")]
    public void RefusesTextThatIsNotADayMonthAndFourDigitYear(string? text)
    {
        Assert.False(DateText.TryParse(text, out _));
    }

    [Theory]
    [InlineData(2026, 1, 1, "1.1.2026")]
    [InlineData(2026, 12, 10, "10.12.2026")]
    public void ShowsDatesWithoutLeadingZeros(int year, int month, int day, string expected)
    {
        Assert.Equal(expected, DateText.Format(new DateOnly(year, month, day)));
    }
}
