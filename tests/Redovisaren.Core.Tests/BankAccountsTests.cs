using Redovisaren.Core.Invoicing;

namespace Redovisaren.Core.Tests;

public class BankAccountsTests
{
    [Theory]
    [InlineData(" fi21 1234 5600 0007 85 ")]
    [InlineData("FI49 5000 9420 0287 30")]
    [InlineData("DE89 3704 0044 0532 0130 00")]
    public void AcceptsAnIbanWithRightCheckDigitsHoweverItIsSpaced(string typed)
    {
        Assert.True(BankAccounts.IsIban(BankAccounts.Normalize(typed)));
    }

    [Theory]
    [InlineData("FI2112345600000786")]
    [InlineData("FI2112345600000758")]
    [InlineData("FI21123456")]
    [InlineData("FIXX12345600000785")]
    [InlineData("2112345600000785FI")]
    public void RefusesAnIbanWithATypingError(string iban)
    {
        Assert.False(BankAccounts.IsIban(iban));
    }

    [Fact]
    public void WritesAnIbanInGroupsOfFour()
    {
        Assert.Equal("FI21 1234 5600 0007 85", BankAccounts.FormatIban("FI2112345600000785"));
    }

    [Theory]
    [InlineData("EXMPFIHH", true)]
    [InlineData("EXMPFIHH123", true)]
    [InlineData("EXMPFIH", false)]
    [InlineData("EXMP12HH", false)]
    [InlineData("EXMPFIHH12", false)]
    public void AcceptsATextWithTheFormOfABic(string bic, bool accepted)
    {
        Assert.Equal(accepted, BankAccounts.IsBic(bic));
    }
}
