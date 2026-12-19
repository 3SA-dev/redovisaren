using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Tests;

public class DebitCreditTests
{
    [Theory]
    [InlineData("1 234,56", "", 123456)]
    [InlineData("", "1 234,56", -123456)]
    [InlineData("", "", 0)]
    [InlineData(" ", null, 0)]
    [InlineData("0,00", "30,48", -3048)]
    [InlineData("30,48", "0", 3048)]
    public void ReadsADebitAsPositiveAndACreditAsNegative(string? debit, string? credit, long expectedCents)
    {
        Assert.Null(DebitCredit.Read(debit, credit, out var amount));
        Assert.Equal(expectedCents, amount.Cents);
    }

    [Theory]
    [InlineData("12,345", "", DebitCreditErrorKind.NotAnAmount)]
    [InlineData("", "abc", DebitCreditErrorKind.NotAnAmount)]
    [InlineData("-12,00", "", DebitCreditErrorKind.Negative)]
    [InlineData("", "-12,00", DebitCreditErrorKind.Negative)]
    [InlineData("12,00", "3,00", DebitCreditErrorKind.BothSides)]
    public void RefusesColumnsThatDoNotGiveOneAmountOnOneSide(string debit, string credit, DebitCreditErrorKind expected)
    {
        Assert.Equal(expected, DebitCredit.Read(debit, credit, out var amount));
        Assert.Equal(Money.Zero, amount);
    }

    [Fact]
    public void WritesAnAmountInTheColumnOfItsSideAndZeroAsEmptyColumns()
    {
        Assert.Equal(("1\u00A0234,56", ""), DebitCredit.Write(new Money(123456)));
        Assert.Equal(("", "1\u00A0234,56"), DebitCredit.Write(new Money(-123456)));
        Assert.Equal(("", ""), DebitCredit.Write(Money.Zero));
    }

    [Fact]
    public void AddsUpEachColumnAsTyped()
    {
        var totals = DebitCredit.Totals([("2 400,00", ""), ("", "100"), ("-15,00", "3 000"), ("", " ")]);

        Assert.Equal(new DebitCreditTotals(new Money(238500), new Money(310000), AllRead: true), totals);
    }

    [Fact]
    public void LeavesFieldsThatAreNotAmountsOutOfTheSumsAndSaysSo()
    {
        var totals = DebitCredit.Totals([("2 400,00", ""), ("", "3.000,00")]);

        Assert.Equal(new DebitCreditTotals(new Money(240000), Money.Zero, AllRead: false), totals);
    }
}
