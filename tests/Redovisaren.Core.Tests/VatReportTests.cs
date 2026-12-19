using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Reports;
using Redovisaren.Core.Vat;
using static Redovisaren.Core.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class VatReportTests
{
    private static readonly VatReturnField[] SalesTaxFields = [VatReturnField.GeneralRateTax, VatReturnField.ReducedRateTax, VatReturnField.LowestRateTax];

    /// <summary>The VAT in a sale of 125,50 € at each rate of 2026, and the field of the tax at that rate.</summary>
    public static TheoryData<VatRateKind, VatReturnField, decimal> VatInASaleAtEachRate() => new()
    {
        { VatRateKind.General, VatReturnField.GeneralRateTax, 25.50m },
        { VatRateKind.Reduced, VatReturnField.ReducedRateTax, 14.93m },
        { VatRateKind.Lowest, VatReturnField.LowestRateTax, 11.41m },
    };

    [Theory]
    [MemberData(nameof(VatInASaleAtEachRate))]
    public void TheVatOnADomesticSaleIsTaxInTheFieldOfItsRate(VatRateKind kind, VatReturnField expected, decimal vat)
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m, kind));

        var report = Report(books);

        Assert.All(SalesTaxFields, field => Assert.Equal(field == expected ? Euros(vat) : Money.Zero, AmountOf(report, field)));
        Assert.Equal(Money.Zero, AmountOf(report, VatReturnField.DeductibleTax));
    }

    /// <summary>The VAT in a purchase of 12,40 € at each rate of 2026.</summary>
    public static TheoryData<VatRateKind, decimal> VatInAPurchaseAtEachRate() => new()
    {
        { VatRateKind.General, 2.52m },
        { VatRateKind.Reduced, 1.47m },
        { VatRateKind.Lowest, 1.13m },
    };

    [Theory]
    [MemberData(nameof(VatInAPurchaseAtEachRate))]
    public void TheVatOnADomesticPurchaseIsDeductibleWhateverItsRate(VatRateKind kind, decimal vat)
    {
        var books = NewLedger();
        Book(books, PurchaseEntry(12.40m, VatCode.DomesticPurchase, kind));

        var report = Report(books);

        Assert.Equal(Euros(vat), AmountOf(report, VatReturnField.DeductibleTax));
        Assert.All(SalesTaxFields, field => Assert.Equal(Money.Zero, AmountOf(report, field)));
    }

    [Fact]
    public void TheVatOnAServiceBoughtFromAbroadIsBothTaxAtItsRateAndDeductibleTax()
    {
        var books = NewLedger();
        Book(books, PurchaseEntry(20.00m, VatCode.ForeignServicePurchase) with { AccountNumber = ItServices });

        var report = Report(books);

        Assert.Equal(Euros(5.10m), AmountOf(report, VatReturnField.GeneralRateTax));
        Assert.Equal(Euros(5.10m), AmountOf(report, VatReturnField.DeductibleTax));
        Assert.Equal(Money.Zero, AmountOf(report, VatReturnField.TaxToPay));
        Assert.Null(AmountOf(report, VatReturnField.EuServicePurchaseTax));
        Assert.Null(AmountOf(report, VatReturnField.EuServicePurchases));
    }

    [Fact]
    public void AnEntryWithoutVatIsInNoField()
    {
        var books = NewLedger();
        Book(books, PurchaseEntry(12.40m, VatCode.None));

        var report = Report(books);

        Assert.All(report.Fields, field =>
        {
            Assert.True(field.Amount is null || field.Amount == Money.Zero);
            Assert.Empty(field.Entries);
        });
    }

    [Fact]
    public void TheTaxToPayIsTheTaxOnSalesMinusTheDeductibleTax()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m));
        Book(books, PurchaseEntry(12.40m));

        Assert.Equal(Euros(22.98m), AmountOf(Report(books), VatReturnField.TaxToPay));
    }

    [Fact]
    public void TheTaxToPayIsBelowZeroWhenMoreVatIsDeductedThanOwed()
    {
        var books = NewLedger();
        Book(books, PurchaseEntry(12.40m));

        Assert.Equal(Euros(-2.52m), AmountOf(Report(books), VatReturnField.TaxToPay));
    }

    [Fact]
    public void ACorrectionTakesAwayTheVatOfTheVoucherItCorrects()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m));
        CorrectOrFail(books, 1, new DateOnly(2026, 3, 16));

        var field = FieldOf(Report(books), VatReturnField.GeneralRateTax);

        Assert.Equal(Money.Zero, field.Amount);
        Assert.Equal([(1, Euros(25.50m)), (2, Euros(-25.50m))], field.Entries.Select(e => (e.Voucher.Number, e.Amount)));
    }

    [Fact]
    public void AFieldShowsTheVouchersBehindItsAmountInTheOrderOfTheJournal()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m, date: new DateOnly(2026, 3, 20)));
        Book(books, SaleEntry(251.00m, date: new DateOnly(2026, 3, 5)));

        var field = FieldOf(Report(books), VatReturnField.GeneralRateTax);

        Assert.Equal(Euros(76.50m), field.Amount);
        Assert.Equal([(2, Euros(51.00m)), (1, Euros(25.50m))], field.Entries.Select(e => (e.Voucher.Number, e.Amount)));
    }

    [Fact]
    public void TheReportCountsOnlyTheVouchersOfItsPeriod()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m, date: new DateOnly(2026, 3, 31)));
        Book(books, SaleEntry(251.00m, date: new DateOnly(2026, 4, 1)));

        var march = Report(books, new ReportPeriod(books.FiscalYear, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31)));

        Assert.Equal(Euros(25.50m), AmountOf(march, VatReturnField.GeneralRateTax));
    }

    [Fact]
    public void TheFieldsThatTheProgramCannotFillInHaveNoAmountInsteadOfZero()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m));

        var notFilled = Report(books).Fields.Where(f => f.Info.Source is VatFieldSource.NotSupported or VatFieldSource.NotForAland).ToList();

        Assert.NotEmpty(notFilled);
        Assert.All(notFilled, field => Assert.Null(field.Amount));
    }

    [Fact]
    public void TheVatAccountsAgreeWithTheVatCodesWhenAllVatHasACode()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m));
        Book(books, PurchaseEntry(12.40m));
        Book(books, PurchaseEntry(20.00m, VatCode.ForeignServicePurchase) with { AccountNumber = ItServices });

        var checks = Report(books).AccountChecks;

        Assert.Equal([InputVat, OutputVat], checks.Select(c => c.AccountNumber));
        Assert.Equal([Euros(7.62m), Euros(-30.60m)], checks.Select(c => c.OnAccount));
        Assert.All(checks, check =>
        {
            Assert.Equal(check.ByVatCodes, check.OnAccount);
            Assert.Empty(check.Differences);
        });
    }

    [Fact]
    public void VatBookedOnAVatAccountWithoutAVatCodeIsADifferenceWithItsVoucher()
    {
        var books = NewLedger();
        Book(books, PurchaseEntry(12.40m));
        BookVatWithoutCode(books, new DateOnly(2026, 3, 16), 20m);

        var checks = Report(books).AccountChecks;

        var input = checks.Single(c => c.AccountNumber == InputVat);
        Assert.Equal(Euros(20m), input.Difference);
        Assert.Equal([(2, Euros(20m))], input.Differences.Select(e => (e.Voucher.Number, e.Amount)));
        Assert.Empty(checks.Single(c => c.AccountNumber == OutputVat).Differences);
    }

    [Fact]
    public void VatWithoutAVatCodeAndItsCorrectionAreBothShownAlthoughTheyCancelOut()
    {
        var books = NewLedger();
        BookVatWithoutCode(books, new DateOnly(2026, 3, 16), 20m);
        CorrectOrFail(books, 1, new DateOnly(2026, 3, 17));

        var input = InputVatCheck(books);

        Assert.Equal(Money.Zero, input.Difference);
        Assert.False(input.Agrees);
        Assert.Equal([(1, Euros(20m)), (2, Euros(-20m))], input.Differences.Select(e => (e.Voucher.Number, e.Amount)));
        Assert.Equal([1, 2], input.PairedInThePeriod.Select(e => e.Voucher.Number));
        Assert.Empty(input.LeftToCheck);
        Assert.False(input.NeedsAttention);
    }

    [Fact]
    public void OnlyTheDifferencesOtherThanAVoucherAndItsCorrectionAreLeftToCheck()
    {
        var books = NewLedger();
        BookVatWithoutCode(books, new DateOnly(2026, 3, 16), 20m);
        CorrectOrFail(books, 1, new DateOnly(2026, 3, 17));
        BookVatWithoutCode(books, new DateOnly(2026, 3, 18), 10m);

        var input = InputVatCheck(books);

        Assert.Equal([1, 2, 3], input.Differences.Select(e => e.Voucher.Number));
        Assert.Equal([1, 2], input.PairedInThePeriod.Select(e => e.Voucher.Number));
        Assert.Equal([(3, Euros(10m))], input.LeftToCheck.Select(e => (e.Voucher.Number, e.Amount)));
        Assert.Equal(input.Difference, Money.Sum(input.LeftToCheck.Select(e => e.Amount)));
        Assert.True(input.NeedsAttention);
    }

    [Fact]
    public void WhenACorrectionIsCorrectedTheLastCorrectionIsLeftToCheck()
    {
        var books = NewLedger();
        BookVatWithoutCode(books, new DateOnly(2026, 3, 16), 20m);
        CorrectOrFail(books, 1, new DateOnly(2026, 3, 17));
        CorrectOrFail(books, 2, new DateOnly(2026, 3, 18));

        var input = InputVatCheck(books);

        Assert.Equal([1, 2], input.PairedInThePeriod.Select(e => e.Voucher.Number));
        Assert.Equal([3], input.LeftToCheck.Select(e => e.Voucher.Number));
    }

    [Fact]
    public void AVoucherAndItsCorrectionInDifferentPeriodsAreNotLeftToCheckButPairedOutsideThePeriod()
    {
        var books = NewLedger();
        BookVatWithoutCode(books, new DateOnly(2026, 3, 16), 20m);
        CorrectOrFail(books, 1, new DateOnly(2026, 4, 2));

        var march = InputVatCheck(books, new ReportPeriod(books.FiscalYear, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31)));
        var april = InputVatCheck(books, new ReportPeriod(books.FiscalYear, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30)));

        Assert.Empty(march.LeftToCheck);
        Assert.Equal([1], march.PairedOutsideThePeriod.Select(e => e.Voucher.Number));
        Assert.True(march.NeedsAttention);
        Assert.Empty(april.LeftToCheck);
        Assert.Equal([2], april.PairedOutsideThePeriod.Select(e => e.Voucher.Number));
        Assert.True(april.NeedsAttention);
    }

    [Fact]
    public void VouchersPairedOutsideThePeriodNeedAttentionAlsoWhenTheirDifferencesCancelOut()
    {
        var books = NewLedger();
        BookVatWithoutCode(books, new DateOnly(2026, 2, 16), 20m);
        CorrectOrFail(books, 1, new DateOnly(2026, 3, 2));
        BookVatWithoutCode(books, new DateOnly(2026, 3, 16), 20m);
        CorrectOrFail(books, 3, new DateOnly(2026, 4, 2));

        var march = InputVatCheck(books, new ReportPeriod(books.FiscalYear, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31)));

        Assert.Equal(Money.Zero, march.Difference);
        Assert.Equal([2, 3], march.PairedOutsideThePeriod.Select(e => e.Voucher.Number));
        Assert.True(march.NeedsAttention);
    }

    [Fact]
    public void VatWithACodeOnAnotherAccountThanTheSettingsSayIsADifference()
    {
        var books = NewLedger();
        Book(books, SaleEntry(125.50m));

        var output = Report(books, accounts: new VatAccounts(InputVat, "2940")).AccountChecks.Single(c => c.AccountNumber == "2940");

        Assert.Equal(Euros(25.50m), output.Difference);
        Assert.Equal([(1, Euros(25.50m))], output.Differences.Select(e => (e.Voucher.Number, e.Amount)));
    }

    [Fact]
    public void OneVatAccountForBothKindsOfVatIsComparedOnce()
    {
        var oneAccount = new VatAccounts(OutputVat, OutputVat);
        var books = NewLedger();
        Book(books, SaleEntry(125.50m), oneAccount);
        Book(books, PurchaseEntry(12.40m), oneAccount);

        var check = Assert.Single(Report(books, accounts: oneAccount).AccountChecks);

        Assert.Equal(Euros(-22.98m), check.OnAccount);
        Assert.Empty(check.Differences);
    }

    /// <summary>VAT that no field takes: a percentage that no rate has had, output VAT on a purchase, and VAT with no VAT code.</summary>
    public static TheoryData<VatCode, decimal, VatLineRole> VatThatNoFieldTakes() => new()
    {
        { VatCode.DomesticSale, 12m, VatLineRole.OutputVat },
        { VatCode.DomesticPurchase, 25.5m, VatLineRole.OutputVat },
        { VatCode.None, 25.5m, VatLineRole.InputVat },
    };

    [Theory]
    [MemberData(nameof(VatThatNoFieldTakes))]
    public void VatThatTheReportCannotPutInAFieldIsShownWithItsVoucherInsteadOfBeingLeftOut(VatCode code, decimal percent, VatLineRole role)
    {
        var vat = new VatTag(code, percent, role);

        var report = Report(BooksWith([new(Sales, Euros(-100m)), new(OutputVat, Euros(-12m), vat), Line(Bank, 112m)]));

        Assert.Equal([1], report.Unplaced.Select(v => v.Number));
        Assert.All(report.Fields, field => Assert.Empty(field.Entries));
    }

    [Fact]
    public void AVoucherWithVatThatTheReportCannotPlaceIsLeftOutWhole()
    {
        var report = Report(BooksWith(
        [
            new(ItServices, Euros(20m), new VatTag(VatCode.ForeignServicePurchase, 12m, VatLineRole.Base)),
            new(InputVat, Euros(2.40m), new VatTag(VatCode.ForeignServicePurchase, 12m, VatLineRole.InputVat)),
            new(OutputVat, Euros(-2.40m), new VatTag(VatCode.ForeignServicePurchase, 12m, VatLineRole.OutputVat)),
            Line(Bank, -20m),
        ]));

        Assert.Equal([1], report.Unplaced.Select(v => v.Number));
        Assert.All(report.Fields, field => Assert.Empty(field.Entries));
        Assert.Equal(Money.Zero, AmountOf(report, VatReturnField.TaxToPay));
    }

    [Fact]
    public void AFieldOfTaxAtARateHasThePercentagesOfThatRateOnTheDaysOfTheReport()
    {
        // The general rate went from 24 % to 25,5 % on 1.9.2024, so a fiscal year from 1.7.2024 has both.
        var acrossTheChange = new Ledger(new FiscalYear(new DateOnly(2024, 7, 1), new DateOnly(2025, 6, 30)), Chart());

        Assert.Equal([24m, 25.5m], FieldOf(Report(acrossTheChange), VatReturnField.GeneralRateTax).Percents);
        Assert.Equal([25.5m], FieldOf(Report(NewLedger()), VatReturnField.GeneralRateTax).Percents);
        Assert.Empty(FieldOf(Report(NewLedger()), VatReturnField.DeductibleTax).Percents);
    }

    [Fact]
    public void OnlyAWholeCalendarYearIsAWholeTaxPeriod()
    {
        var books = NewLedger();
        var fromJuly = new Ledger(new FiscalYear(new DateOnly(2025, 7, 1), new DateOnly(2026, 6, 30)), Chart());

        Assert.True(Report(books).IsWholeTaxPeriod);
        Assert.False(Report(books, new ReportPeriod(books.FiscalYear, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31))).IsWholeTaxPeriod);
        Assert.False(Report(fromJuly).IsWholeTaxPeriod);
    }

    private static readonly VatLineRole[] VatRoles = [VatLineRole.InputVat, VatLineRole.OutputVat];

    /// <summary>A percentage that the rate table knows, and one that it has never had.</summary>
    private static readonly decimal[] KnownAndUnknownPercents = [25.5m, 12m];

    /// <summary>A line of VAT for every VAT code, either kind of VAT and both percentages.</summary>
    public static TheoryData<VatCode, VatLineRole, decimal> EveryVatLine() =>
        new(from code in Enum.GetValues<VatCode>()
            from role in VatRoles
            from percent in KnownAndUnknownPercents
            select (code, role, percent));

    [Theory]
    [MemberData(nameof(EveryVatLine))]
    public void TheVatOfEveryLineIsEitherInAFieldOrShownWithItsVoucher(VatCode code, VatLineRole role, decimal percent)
    {
        var vat = role == VatLineRole.OutputVat ? Euros(-12m) : Euros(12m);

        var report = Report(BooksWith([new(VatBooking.AccountFor(role), vat, new VatTag(code, percent, role)), new(Bank, -vat)]));

        var inAField = report.Fields.Any(field => field.Entries.Any(entry => entry.Voucher.Number == 1 && entry.Amount == Euros(12m)));
        var shown = report.Unplaced.Any(voucher => voucher.Number == 1);
        Assert.True(inAField != shown, $"The VAT of {code} at {percent} % as {role} must be in a field or shown with its voucher, and not both.");
    }

    /// <summary>Every VAT code and kind of rate that the receipt form offers.</summary>
    public static TheoryData<VatCode, VatRateKind> EveryVatOfAnEntry() => new(EntryVat.Supported);

    [Theory]
    [MemberData(nameof(EveryVatOfAnEntry))]
    public void EveryVatThatAReceiptOffersIsBookedIntoTheFieldsOfTheReturn(VatCode code, VatRateKind kind)
    {
        var books = NewLedger();
        Book(books, code == VatCode.DomesticSale ? SaleEntry(125.50m, kind) : PurchaseEntry(125.50m, code, kind));

        var report = Report(books);

        var vat = books.Vouchers.Single().Lines.Where(line => line.Vat is { Role: not VatLineRole.Base }).ToList();
        Assert.Equal(code != VatCode.None, vat.Count > 0);
        Assert.Empty(report.Unplaced);
        Assert.Equal(-Money.Sum(vat.Select(line => line.Amount)), AmountOf(report, VatReturnField.TaxToPay));
    }

    /// <summary>Books with one voucher as the file can hold it, also with VAT that the program would not book today.</summary>
    private static Ledger BooksWith(IEnumerable<VoucherLine> lines) =>
        new(Year2026(), Chart(), [Voucher.Restore(1, new DateOnly(2026, 3, 2), "Moms", lines, correctsNumber: null)]);

    private static VatReport Report(Ledger books, ReportPeriod? period = null, VatAccounts? accounts = null) =>
        new(books, period ?? ReportPeriod.WholeYear(books.FiscalYear), accounts ?? VatBooking, VatRateTable.Finland);

    private static VatReportField FieldOf(VatReport report, VatReturnField field) => report.Fields.Single(f => f.Info.Field == field);

    private static Money? AmountOf(VatReport report, VatReturnField field) => FieldOf(report, field).Amount;

    /// <summary>Books an entry as the receipt form does.</summary>
    private static void Book(Ledger books, SimpleEntry entry, VatAccounts? accounts = null) => BookOrFail(books, Build(entry, accounts));

    /// <summary>Books VAT on the input VAT account without a VAT code, as on the Fri tab: office supplies with 25 % VAT on top.</summary>
    private static void BookVatWithoutCode(Ledger books, DateOnly date, decimal vat) =>
        BookOrFail(books, new VoucherDraft(date, "Kontorsmaterial", [Line(OfficeSupplies, 4 * vat), Line(InputVat, vat), Line(Bank, -5 * vat)]));

    private static VatAccountCheck InputVatCheck(Ledger books, ReportPeriod? period = null) =>
        Report(books, period).AccountChecks.Single(c => c.AccountNumber == InputVat);
}
