using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class SimpleEntryBuilderTests
{
    private static readonly DateOnly March2026 = new(2026, 3, 15);

    private static VoucherDraft Build(SimpleEntry entry)
    {
        var result = SimpleEntryBuilder.Build(entry, VatBooking, VatRateTable.Finland);
        Assert.True(result.Succeeded, $"Expected a voucher but got {result.Error}.");
        return result.Draft!;
    }

    private static EntryErrorKind? ErrorOf(SimpleEntry entry) =>
        SimpleEntryBuilder.Build(entry, VatBooking, VatRateTable.Finland).Error;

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
        var entry = new SimpleEntry(March2026, "Support", EntryDirection.Income, Euros(125.50m), Sales, Bank, VatCode.DomesticSale);
        var draft = Build(entry);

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

    [Fact]
    public void UsesTheVatPrintedOnTheReceiptWhenGiven()
    {
        var draft = Build(PurchaseEntry(10.00m) with { VatAmount = Euros(2.04m) });

        Assert.Equal(Euros(2.04m), AmountOn(draft, InputVat));
        Assert.Equal(Euros(7.96m), AmountOn(draft, OfficeSupplies));
    }

    [Theory]
    [InlineData(VatCode.DomesticSale, EntryDirection.Expense)]
    [InlineData(VatCode.DomesticPurchase, EntryDirection.Income)]
    [InlineData(VatCode.ForeignServicePurchase, EntryDirection.Income)]
    public void RefusesAVatCodeThatDoesNotFitTheDirection(VatCode code, EntryDirection direction)
    {
        var entry = new SimpleEntry(March2026, "Fel", direction, Euros(10m), OfficeSupplies, OwnerLoan, code);
        Assert.Equal(EntryErrorKind.VatCodeDoesNotMatchDirection, ErrorOf(entry));
    }

    [Fact]
    public void RefusesADateWithoutAKnownVatRate()
    {
        Assert.Equal(EntryErrorKind.NoVatRateForDate, ErrorOf(PurchaseEntry(10m, date: new DateOnly(2023, 6, 1))));
    }

    [Theory]
    [InlineData(10.00, 10.00)]
    [InlineData(10.00, -1.00)]
    [InlineData(10.00, 12.00)]
    public void RefusesAPrintedVatThatCannotBeRight(double amount, double vat)
    {
        var entry = PurchaseEntry((decimal)amount) with { VatAmount = Euros((decimal)vat) };
        Assert.Equal(EntryErrorKind.VatAmountOutOfRange, ErrorOf(entry));
    }

    [Fact]
    public void RefusesAPrintedVatForAForeignService()
    {
        var entry = PurchaseEntry(20m, VatCode.ForeignServicePurchase) with { VatAmount = Euros(5.10m) };
        Assert.Equal(EntryErrorKind.VatAmountNotAllowed, ErrorOf(entry));
    }

    [Theory]
    [InlineData(AccountType.Revenue, 1)]
    [InlineData(AccountType.Expense, -1)]
    [InlineData(AccountType.Asset, -1)]
    [InlineData(AccountType.Liability, -1)]
    [InlineData(AccountType.Equity, -1)]
    public void MoneyComesInOnARevenueAccountAndGoesOutOnAnyOther(AccountType type, int signOnPaymentAccount)
    {
        var entry = PurchaseEntry(10m, VatCode.None) with { Direction = EntryDirections.For(type) };
        Assert.Equal(Euros(10m * signOnPaymentAccount), AmountOn(Build(entry), OwnerLoan));
    }

    [Fact]
    public void RefusesAZeroAmount()
    {
        Assert.Equal(EntryErrorKind.ZeroAmount, ErrorOf(PurchaseEntry(0m)));
    }
}
