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
}
