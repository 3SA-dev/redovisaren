using System.Globalization;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class ReportTests
{
    private static readonly ReportPeriod March = Period("2026-03-01", "2026-03-31");

    [Fact]
    public void TheJournalShowsTheVouchersOfThePeriodByDateAndOnTheSameDayByNumber()
    {
        var journal = new Journal(Books(), March);

        Assert.Equal([4, 1, 6, 5], journal.Vouchers.Select(v => v.Number));
    }

    [Fact]
    public void TheJournalAddsUpTheDebitsAndTheCreditsOfThePeriod()
    {
        var journal = new Journal(Books(), March);

        Assert.Equal((Euros(35.40m), Euros(35.40m)), journal.Sums);
    }

    [Theory]
    [InlineData("2026-03-01", "2026-03-31", null)]
    [InlineData("2026-01-01", "2026-12-31", null)]
    [InlineData("2026-05-05", "2026-05-05", null)]
    [InlineData("2026-03-31", "2026-03-01", ReportPeriodErrorKind.EndsBeforeStart)]
    [InlineData("2025-12-31", "2026-01-31", ReportPeriodErrorKind.OutsideFiscalYear)]
    [InlineData("2026-12-01", "2027-01-01", ReportPeriodErrorKind.OutsideFiscalYear)]
    public void AReportPeriodEndsAfterItStartsAndLiesWithinTheFiscalYear(string start, string end, ReportPeriodErrorKind? expected)
    {
        Assert.Equal(expected, ReportPeriod.Check(Year2026(), Date(start), Date(end)));
    }

    [Fact]
    public void AReportCannotShowAPeriodOutsideTheFiscalYearOfItsBooks()
    {
        var year2027 = new FiscalYear(Date("2027-01-01"), Date("2027-12-31"));

        Assert.Throws<ArgumentException>(() => new GeneralLedger(Books(), ReportPeriod.WholeYear(year2027)));
    }

    [Fact]
    public void TheGeneralLedgerOfTheWholeYearGoesFromTheOpeningBalancesToTheBalancesOfTheBooks()
    {
        var books = Books();

        var accounts = new GeneralLedger(books, ReportPeriod.WholeYear(books.FiscalYear)).Accounts;

        Assert.Equal([Bank, OwnerLoan, Sales, ItServices, OfficeSupplies], accounts.Select(a => a.Number));
        Assert.All(accounts, account =>
        {
            Assert.Equal(books.OpeningBalances.GetValueOrDefault(account.Number), account.OpeningBalance);
            Assert.Equal(books.Balance(account.Number), account.ClosingBalance);
        });
    }

    [Fact]
    public void TheGeneralLedgerShowsEachLineOfAnAccountWithTheBalanceAfterItAlsoForACorrection()
    {
        var books = Books();

        var supplies = new GeneralLedger(books, ReportPeriod.WholeYear(books.FiscalYear)).Accounts.Single(a => a.Number == OfficeSupplies);

        Assert.Equal([4, 1, 6, 5, 3], supplies.Entries.Select(e => e.Voucher.Number));
        Assert.Equal([Euros(7.60m), Euros(20.00m), Euros(23.00m), Euros(10.60m), Euros(15.60m)], supplies.Entries.Select(e => e.Balance));
        Assert.Equal((Euros(28.00m), Euros(12.40m)), supplies.Sums);
    }

    [Fact]
    public void TheGeneralLedgerOfAPeriodStartsAtTheBalancesOnItsFirstDayAndEndsWhereTheNextPeriodStarts()
    {
        var books = Books();

        var march = new GeneralLedger(books, March).Accounts;
        var rest = new GeneralLedger(books, Period("2026-04-01", "2026-12-31")).Accounts;

        Assert.Equal([Bank, OwnerLoan, Sales, OfficeSupplies], march.Select(a => a.Number));
        Assert.Equal([Euros(2500m), Euros(-2400m), Euros(-100m), Money.Zero], march.Select(a => a.OpeningBalance));
        Assert.Equal([Euros(2500m), Euros(-2410.60m), Euros(-100m), Euros(10.60m)], march.Select(a => a.ClosingBalance));
        Assert.Empty(march.Single(a => a.Number == Bank).Entries);
        Assert.Equal((Euros(12.40m), Euros(23.00m)), march.Single(a => a.Number == OwnerLoan).Sums);
        Assert.Equal(march.Select(a => (a.Number, a.ClosingBalance)), rest.Select(a => (a.Number, a.OpeningBalance)));
    }

    [Fact]
    public void TheGeneralLedgerLeavesOutAccountsWithNeitherABalanceNorLinesInThePeriod()
    {
        var accounts = new GeneralLedger(Books(), Period("2026-02-01", "2026-02-28")).Accounts;

        Assert.Equal([Bank, OwnerLoan, Sales], accounts.Select(a => a.Number));
    }

    /// <summary>
    /// Made-up books with opening balances and vouchers whose numbers are not in the order of their dates, as when a
    /// receipt is booked late. Voucher 5 corrects voucher 1, and voucher 8 corrects voucher 7, so that IT services
    /// have no balance after January.
    /// </summary>
    private static Ledger Books() => new(
        Year2026(),
        Chart(),
        [
            Restored(1, Purchase(12.40m, Date("2026-03-15"))),
            Restored(2, new VoucherDraft(Date("2026-02-10"), "Försäljning", [Line(Bank, 100m), Line(Sales, -100m)])),
            Restored(3, Purchase(5m, Date("2026-04-01"))),
            Restored(4, Purchase(7.60m, Date("2026-03-02"), "Pärmar")),
            Restored(5, Purchase(-12.40m, Date("2026-03-20"), "Rättelse av verifikat 1"), corrects: 1),
            Restored(6, Purchase(3m, Date("2026-03-15"), "Tejp")),
            Restored(7, new VoucherDraft(Date("2026-01-05"), "Webbhotell", [Line(ItServices, 50m), Line(OwnerLoan, -50m)])),
            Restored(8, new VoucherDraft(Date("2026-01-06"), "Rättelse av verifikat 7", [Line(ItServices, -50m), Line(OwnerLoan, 50m)]), corrects: 7),
        ],
        Balances((Bank, 2400m), (OwnerLoan, -2400m)));

    private static Voucher Restored(int number, VoucherDraft draft, int? corrects = null) =>
        Voucher.Restore(number, draft.Date, draft.Description, draft.Lines, corrects);

    private static ReportPeriod Period(string start, string end) => new(Year2026(), Date(start), Date(end));

    private static DateOnly Date(string isoDate) => DateOnly.Parse(isoDate, CultureInfo.InvariantCulture);
}
