namespace Redovisaren.Core.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData(123456, "1\u00A0234,56")]
    [InlineData(-123456789, "-1\u00A0234\u00A0567,89")]
    [InlineData(0, "0,00")]
    [InlineData(-5, "-0,05")]
    [InlineData(100000, "1\u00A0000,00")]
    public void FormatsWithDecimalCommaAndNoBreakSpaceBetweenThousands(long cents, string expected)
    {
        Assert.Equal(expected, new Money(cents).ToString());
    }

    [Theory]
    [InlineData("1 234,56", 123456)]
    [InlineData("1\u00A0234,56", 123456)]
    [InlineData("1234.56", 123456)]
    [InlineData("1234,5", 123450)]
    [InlineData("12", 1200)]
    [InlineData(" -12,00 € ", -1200)]
    [InlineData("\u2212" + "5,10", -510)]
    public void ReadsAmountsAsPeopleTypeThem(string text, long expectedCents)
    {
        Assert.True(Money.TryParse(text, out var amount));
        Assert.Equal(expectedCents, amount.Cents);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1,234")]
    [InlineData("1,")]
    [InlineData(",5")]
    [InlineData("1.234,56")]
    [InlineData("--5")]
    [InlineData("99999999999999999999")]
    public void RefusesTextThatIsNotAnAmountWithAtMostTwoDecimals(string text)
    {
        Assert.False(Money.TryParse(text, out _));
    }

    [Theory]
    [InlineData("999 999 999 999,99", true)]
    [InlineData("-999 999 999 999,99", true)]
    [InlineData("1 000 000 000 000,00", false)]
    [InlineData("-1 000 000 000 000", false)]
    public void ReadsOnlyAmountsSmallEnoughToAddUpWithoutOverflow(string text, bool readable)
    {
        Assert.Equal(readable, Money.TryParse(text, out _));
    }

    [Fact]
    public void ReadsBackWhatItFormats()
    {
        for (var cents = -250_000L; cents <= 250_000L; cents += 997)
        {
            var amount = new Money(cents);
            Assert.True(Money.TryParse(amount.ToString(), out var parsed));
            Assert.Equal(amount, parsed);
        }
    }

    [Fact]
    public void RefusesEurosWithMoreThanTwoDecimals()
    {
        Assert.Throws<ArgumentException>(() => Money.FromEuros(1.005m));
    }

    [Fact]
    public void OverflowIsAnErrorNotAWrongAmount()
    {
        Assert.Throws<OverflowException>(() => new Money(long.MaxValue) + new Money(1));
    }
}
