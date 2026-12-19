using Redovisaren.Core.Accounting;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class ChartOfAccountsTests
{
    [Theory]
    [InlineData("", "Kassa", new[] { AccountErrorKind.MissingNumber })]
    [InlineData("19 10", "Kassa", new[] { AccountErrorKind.NumberNotDigits })]
    [InlineData(" 1900", "Kassa", new[] { AccountErrorKind.NumberNotDigits })]
    [InlineData("1900", " ", new[] { AccountErrorKind.MissingName })]
    [InlineData(Bank, "Ett annat bankkonto", new[] { AccountErrorKind.NumberInUse })]
    [InlineData("", "", new[] { AccountErrorKind.MissingNumber, AccountErrorKind.MissingName })]
    public void ANewAccountNeedsAFreeNumberOfDigitsAndAName(string number, string name, AccountErrorKind[] expected)
    {
        Assert.Equal(expected, Chart().CheckAccount(number, name));
    }

    [Fact]
    public void AChangedAccountMayKeepItsNumberButNotTakeTheNumberOfAnother()
    {
        Assert.Empty(Chart().CheckAccount(Bank, "Bankkonto i Nordea", replacing: Bank));
        Assert.Empty(Chart().CheckAccount("1911", "Bankkonto i Nordea", replacing: Bank));
        Assert.Equal([AccountErrorKind.NumberInUse], Chart().CheckAccount(OwnerLoan, "Bankkonto i Nordea", replacing: Bank));
    }

    [Fact]
    public void AnAccountThatFailsTheCheckCannotBeMade()
    {
        Assert.Throws<ArgumentException>(() => new Account("19 10", "Kassa", AccountType.Asset));
        Assert.Throws<ArgumentException>(() => new Account("1900", " ", AccountType.Asset));
    }

    [Fact]
    public void EveryLineIsInOnePlaceOfTheFormulasForOneKindOfAccount()
    {
        // Income and costs share the lines of the income statement; every other line is for one type of account. A line
        // missing here could never be chosen, and one in two places would be counted twice.
        AccountType[] kinds = [AccountType.Asset, AccountType.Equity, AccountType.Liability, AccountType.Revenue];

        Assert.Equal(Enum.GetValues<StatementLine>().Order(), kinds.SelectMany(StatementLayout.LinesFor).Order());
        Assert.Equal(StatementLayout.LinesFor(AccountType.Revenue), StatementLayout.LinesFor(AccountType.Expense));
    }

    [Fact]
    public void AnAccountCanOnlyBePutOnALineForItsType()
    {
        Assert.Throws<ArgumentException>(() => new Account("1900", "Kassa", AccountType.Asset, line: StatementLine.NetTurnover));
        Assert.Throws<ArgumentException>(() => new Account("2000", "Aktiekapital", AccountType.Equity, line: StatementLine.ShortTermLiabilities));
        Assert.Throws<ArgumentException>(() => new Account("3000", "Försäljning", AccountType.Revenue, line: StatementLine.CashAndBank));
        Assert.Equal(StatementLine.OtherOperatingExpenses, new Account("7600", "Kontorsmaterial", AccountType.Expense, line: StatementLine.OtherOperatingExpenses).Line);
    }
}
