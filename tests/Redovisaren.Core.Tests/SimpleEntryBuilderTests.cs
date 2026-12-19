using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;
using static Redovisaren.Core.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class SimpleEntryBuilderTests
{
    private static readonly DateOnly March2026 = new(2026, 3, 15);

    private static EntryErrorKind? ErrorOf(SimpleEntry entry) =>
        SimpleEntryBuilder.Build(entry, Chart(), VatBooking, VatRateTable.Finland).Error;

    private static Money AmountOn(VoucherDraft draft, string account) =>
        Money.Sum(draft.Lines.Where(l => l.AccountNumber == account).Select(l => l.Amount));

    [Fact]
    public void DomesticPurchaseSplitsTheVatOutOfThePaidAmount()
    {
        var draft = Build(PurchaseEntry(12.55m));

        Assert.Equal(Euros(10.00m), AmountOn(draft, OfficeSupplies));
        Assert.Equal(Euros(2.55m), AmountOn(draft, InputVat));
        Assert.Equal(Euros(-12.55m), AmountOn(draft, OwnerLoan));
    }

    [Theory]
    [InlineData(VatRateKind.General)]
    [InlineData(VatRateKind.Reduced)]
    [InlineData(VatRateKind.Lowest)]
    public void CostPlusVatIsAlwaysExactlyThePaidAmount(VatRateKind kind)
    {
        Assert.True(VatRateTable.Finland.TryGetPercent(kind, March2026, out var percent));
        for (var cents = 1L; cents <= 20_000L; cents += 7)
        {
            var draft = Build(PurchaseEntry(cents / 100m, kind: kind));
            var cost = AmountOn(draft, OfficeSupplies);
            var vat = AmountOn(draft, InputVat);

            Assert.Equal(new Money(cents), cost + vat);
            Assert.True(Money.Sum(draft.Lines.Select(l => l.Amount)).IsZero);

            // The VAT is the exact share of the paid amount, rounded to the nearest cent.
            var exactVatInCents = cents * percent / (100m + percent);
            Assert.True(Math.Abs(vat.Cents - exactVatInCents) <= 0.5m, $"{cents} cents gave {vat.Cents} cents of VAT.");
        }
    }

    [Fact]
    public void DomesticSaleOwesTheVatIncludedInTheReceivedAmount()
    {
        var draft = Build(SaleEntry(125.50m));

        Assert.Equal(Euros(125.50m), AmountOn(draft, Bank));
        Assert.Equal(Euros(-100.00m), AmountOn(draft, Sales));
        Assert.Equal(Euros(-25.50m), AmountOn(draft, OutputVat));
    }

    [Fact]
    public void ForeignServiceIsTaxedByTheBuyerAndTheVatCancelsOut()
    {
        var draft = Build(PurchaseEntry(20.00m, VatCode.ForeignServicePurchase) with { AccountNumber = ItServices });

        Assert.Equal(Euros(20.00m), AmountOn(draft, ItServices));
        Assert.Equal(Euros(-20.00m), AmountOn(draft, OwnerLoan));
        Assert.Equal(Euros(5.10m), AmountOn(draft, InputVat));
        Assert.Equal(Euros(-5.10m), AmountOn(draft, OutputVat));

        // Both VAT amounts are tagged for the VAT return, as owed and as deductible.
        Assert.Contains(draft.Lines, l => l.Vat is { Role: VatLineRole.OutputVat, Code: VatCode.ForeignServicePurchase });
        Assert.Contains(draft.Lines, l => l.Vat is { Role: VatLineRole.InputVat, Code: VatCode.ForeignServicePurchase });
    }

    /// <summary>
    /// A service bought from abroad for 3,00 €, and a credit for it. The VAT of 25,5 % is 0,765 €, exactly half a cent,
    /// which rounding half to even would make 0,76 €.
    /// </summary>
    public static TheoryData<decimal, decimal> ServicesWithHalfACentOfVat() => new()
    {
        { 3.00m, 0.77m },
        { -3.00m, -0.77m },
    };

    [Theory]
    [MemberData(nameof(ServicesWithHalfACentOfVat))]
    public void HalfACentOfVatIsRoundedAwayFromZero(decimal paid, decimal vat)
    {
        var draft = Build(PurchaseEntry(paid, VatCode.ForeignServicePurchase) with { AccountNumber = ItServices });

        Assert.Equal(Euros(vat), AmountOn(draft, InputVat));
        Assert.Equal(Euros(-vat), AmountOn(draft, OutputVat));
    }

    [Fact]
    public void CreditNoteMirrorsThePurchase()
    {
        var purchase = Build(PurchaseEntry(12.55m));
        var credit = Build(PurchaseEntry(-12.55m));

        Assert.Equal(purchase.Lines.Count, credit.Lines.Count);
        foreach (var account in new[] { OfficeSupplies, InputVat, OwnerLoan })
        {
            Assert.Equal(AmountOn(purchase, account).Negate(), AmountOn(credit, account));
        }
    }

    [Fact]
    public void UsesTheRateThatAppliedOnTheDateOfTheEntry()
    {
        var before = Build(PurchaseEntry(11.40m, kind: VatRateKind.Reduced, date: new DateOnly(2025, 12, 31)));
        var after = Build(PurchaseEntry(11.40m, kind: VatRateKind.Reduced, date: new DateOnly(2026, 1, 1)));

        Assert.All(before.Lines.Where(l => l.Vat is not null), l => Assert.Equal(14m, l.Vat!.Percent));
        Assert.All(after.Lines.Where(l => l.Vat is not null), l => Assert.Equal(13.5m, l.Vat!.Percent));
        Assert.NotEqual(AmountOn(before, InputVat), AmountOn(after, InputVat));
    }

    [Fact]
    public void NoVatMovesTheAmountWithoutVatLines()
    {
        var draft = Build(PurchaseEntry(3.00m, VatCode.None));

        Assert.Equal(2, draft.Lines.Count);
        Assert.Equal(Euros(3.00m), AmountOn(draft, OfficeSupplies));
        Assert.Equal(Euros(-3.00m), AmountOn(draft, OwnerLoan));
    }

    [Fact]
    public void VatThatRoundsToZeroGivesNoEmptyLine()
    {
        var draft = Build(PurchaseEntry(0.01m, kind: VatRateKind.Reduced));

        Assert.DoesNotContain(draft.Lines, l => l.Amount.IsZero);
        Assert.Empty(VoucherValidator.Validate(draft, Chart(), Year2026()));
    }

    [Theory]
    [InlineData(VatCode.DomesticSale, OfficeSupplies)]
    [InlineData(VatCode.DomesticSale, Bank)]
    [InlineData(VatCode.DomesticPurchase, Sales)]
    [InlineData(VatCode.ForeignServicePurchase, Sales)]
    public void RefusesAVatCodeThatDoesNotFitTheAccount(VatCode code, string account)
    {
        var entry = new SimpleEntry(March2026, "Fel", Euros(10m), account, OwnerLoan, code);
        Assert.Equal(EntryErrorKind.VatCodeDoesNotFitAccount, ErrorOf(entry));
    }

    [Fact]
    public void RefusesAnAccountThatIsNotInTheChart()
    {
        Assert.Equal(EntryErrorKind.UnknownAccount, ErrorOf(PurchaseEntry(10m) with { AccountNumber = "7999" }));
    }

    [Fact]
    public void RefusesADateWithoutAKnownVatRate()
    {
        Assert.Equal(EntryErrorKind.NoVatRateForDate, ErrorOf(PurchaseEntry(10m, date: new DateOnly(2023, 6, 1))));
    }

    [Theory]
    [InlineData(AccountType.Revenue, 1)]
    [InlineData(AccountType.Expense, -1)]
    [InlineData(AccountType.Asset, -1)]
    [InlineData(AccountType.Liability, -1)]
    [InlineData(AccountType.Equity, -1)]
    public void MoneyComesInOnARevenueAccountAndGoesOutOnAnyOther(AccountType type, int signOnPaymentAccount)
    {
        // Any account of the type but the one paid from.
        var chart = new ChartOfAccounts([.. Accounts(), new Account(ShareCapital, "Aktiekapital", AccountType.Equity)]);
        var account = chart.Accounts.First(candidate => candidate.Type == type && candidate.Number != OwnerLoan);
        var entry = PurchaseEntry(10m, VatCode.None) with { AccountNumber = account.Number };

        var result = SimpleEntryBuilder.Build(entry, chart, VatBooking, VatRateTable.Finland);
        Assert.Equal(Euros(10m * signOnPaymentAccount), AmountOn(result.Draft!, OwnerLoan));
    }

    [Fact]
    public void RefusesAZeroAmount()
    {
        Assert.Equal(EntryErrorKind.ZeroAmount, ErrorOf(PurchaseEntry(0m)));
    }
}
