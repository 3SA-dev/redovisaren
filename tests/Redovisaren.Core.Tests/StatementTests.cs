using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using static Redovisaren.Core.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class StatementTests
{
    [Fact]
    public void TheIncomeStatementShowsTheIncomeMinusTheCostsOfEachLineAndTheResultsOfTheFormula()
    {
        var books = Books();
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));
        BookOrFail(books, Purchase(300m, Date("2026-03-05"), "IT-tjänster", ItServices));
        BookOrFail(books, Purchase(100m, Date("2026-03-15")));

        var statement = new IncomeStatement(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                OnLine(StatementLine.NetTurnover, 1000m),
                OnLine(StatementLine.MaterialsAndServices, -300m),
                OnLine(StatementLine.OtherOperatingExpenses, -100m),
                Result(StatementCaption.OperatingProfit, 600m),
                Result(StatementCaption.ProfitBeforeAppropriationsAndTaxes, 600m),
                Result(StatementCaption.ProfitForThePeriod, 600m),
            ],
            Rows(statement.Entries));
        Assert.Equal(Euros(600m), statement.Profit);
        Assert.Equal([new StatementAccount(Sales, Euros(1000m))], statement.Entries[0].Accounts);
    }

    [Fact]
    public void TheIncomeStatementOfAPeriodHasOnlyTheVouchersDatedInIt()
    {
        var books = Books();
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));
        BookOrFail(books, Purchase(100m, Date("2026-03-15")));

        var march = new IncomeStatement(books, Period("2026-03-01", "2026-03-31"));

        Assert.Equal(Euros(-100m), march.Profit);
        Assert.DoesNotContain(march.Entries, entry => entry.Line == StatementLine.NetTurnover);
    }

    [Fact]
    public void ACorrectionTakesAwayWhatItCorrectsFromTheStatements()
    {
        var books = Books();
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));
        var mistake = BookOrFail(books, Purchase(300m, Date("2026-03-05"), "IT-tjänster", ItServices));
        CorrectOrFail(books, mistake.Number, Date("2026-03-06"));

        var year = ReportPeriod.WholeYear(books.FiscalYear);
        var statement = new IncomeStatement(books, year);
        var sheet = new BalanceSheet(books, year);

        Assert.DoesNotContain(statement.Entries, entry => entry.Line == StatementLine.MaterialsAndServices);
        Assert.Equal(Euros(1000m), statement.Profit);
        Assert.DoesNotContain(sheet.Entries, entry => entry.Line == StatementLine.ShortTermLiabilities);
    }

    [Fact]
    public void AnAccountWithoutALineIsShownBeforeTheProfitAndIsPartOfIt()
    {
        var books = Books(WithoutLine(OfficeSupplies));
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));
        BookOrFail(books, Purchase(100m, Date("2026-03-15")));

        var statement = new IncomeStatement(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                OnLine(StatementLine.NetTurnover, 1000m),
                Result(StatementCaption.OperatingProfit, 1000m),
                Result(StatementCaption.ProfitBeforeAppropriationsAndTaxes, 1000m),
                Unassigned(side: null, -100m),
                Result(StatementCaption.ProfitForThePeriod, 900m),
            ],
            Rows(statement.Entries));
        Assert.Equal([new StatementAccount(OfficeSupplies, Euros(-100m))], statement.Entries[3].Accounts);
    }

    [Fact]
    public void TheBalanceSheetBalancesWithThePeriodsProfitInTheEquity()
    {
        var books = Books();
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));
        BookOrFail(books, Purchase(100m, Date("2026-03-15")));

        var sheet = new BalanceSheet(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                Heading(StatementCaption.Assets),
                Heading(StatementCaption.CurrentAssets),
                OnLine(StatementLine.CashAndBank, 3500m),
                Sum(StatementCaption.CurrentAssets, 3500m),
                Sum(StatementCaption.Assets, 3500m),
                Heading(StatementCaption.EquityAndLiabilities),
                Heading(StatementCaption.Equity),
                OnLine(StatementLine.ShareCapital, 2500m),
                Profit(900m),
                Sum(StatementCaption.Equity, 3400m),
                Heading(StatementCaption.Liabilities),
                OnLine(StatementLine.ShortTermLiabilities, 100m),
                Sum(StatementCaption.Liabilities, 100m),
                Sum(StatementCaption.EquityAndLiabilities, 3500m),
            ],
            Rows(sheet.Entries));
        Assert.Equal(sheet.TotalAssets, sheet.TotalEquityAndLiabilities);
        Assert.Equal(Euros(900m), sheet.Profit);
    }

    [Fact]
    public void ALossFromEarlierYearsIsCarriedOnFromTheOpeningBalancesTogetherWithTheLossOfThePeriod()
    {
        var books = Books(openingBalances: Balances((Bank, 1000m), (RetainedEarnings, 1500m), (ShareCapital, -2500m)));
        BookOrFail(books, Purchase(200m, Date("2026-03-15")));

        var sheet = new BalanceSheet(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                Heading(StatementCaption.Equity),
                OnLine(StatementLine.ShareCapital, 2500m),
                OnLine(StatementLine.RetainedEarnings, -1500m),
                Profit(-200m),
                Sum(StatementCaption.Equity, 800m),
            ],
            Rows(sheet.Entries).SkipWhile(row => row.Caption != StatementCaption.Equity).Take(5));
        Assert.Equal(Euros(1000m), sheet.TotalAssets);
        Assert.Equal(Euros(1000m), sheet.TotalEquityAndLiabilities);
    }

    [Fact]
    public void TheBalanceSheetOfAPeriodShowsTheBalancesAtItsEndWithTheProfitSinceTheStartOfTheFiscalYear()
    {
        var books = Books();
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));
        BookOrFail(books, Purchase(100m, Date("2026-03-15")));
        BookOrFail(books, Sale(500m, Date("2026-04-02")));

        var sheet = new BalanceSheet(books, Period("2026-03-01", "2026-03-31"));

        Assert.Equal(Date("2026-03-31"), sheet.Date);
        Assert.Equal(Date("2026-01-01"), sheet.ProfitFrom);
        Assert.Equal(Euros(900m), sheet.Profit);
        Assert.Equal(Euros(3500m), sheet.TotalAssets);
        Assert.Equal(sheet.TotalAssets, sheet.TotalEquityAndLiabilities);
    }

    [Fact]
    public void AnAccountWithoutALineIsShownOnItsSideOfTheBalanceSheetWhichStillBalances()
    {
        var books = Books(WithoutLine(Bank));
        BookOrFail(books, Sale(1000m, Date("2026-02-10")));

        var sheet = new BalanceSheet(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                Heading(StatementCaption.Assets),
                Unassigned(StatementCaption.Assets, 3500m),
                Sum(StatementCaption.Assets, 3500m),
            ],
            Rows(sheet.Entries).Take(3));
        Assert.Equal([new StatementAccount(Bank, Euros(3500m))], sheet.Entries[1].Accounts);
        Assert.Equal(sheet.TotalAssets, sheet.TotalEquityAndLiabilities);
    }

    [Fact]
    public void ALiabilityWithoutALineIsShownAsAPositiveAmountOnTheSideOfTheLiabilities()
    {
        var books = Books(WithoutLine(OwnerLoan));
        BookOrFail(books, Purchase(100m, Date("2026-03-15")));

        var sheet = new BalanceSheet(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                Sum(StatementCaption.Equity, 2400m),
                Unassigned(StatementCaption.EquityAndLiabilities, 100m),
                Sum(StatementCaption.EquityAndLiabilities, 2500m),
            ],
            Rows(sheet.Entries).TakeLast(3));
        Assert.Equal([new StatementAccount(OwnerLoan, Euros(100m))], sheet.Entries[^2].Accounts);
        Assert.Equal(Euros(2500m), sheet.TotalAssets);
        Assert.Equal(sheet.TotalAssets, sheet.TotalEquityAndLiabilities);
    }

    [Fact]
    public void TheEquityAlwaysShowsThePeriodsProfitAlsoInBooksWithoutAnything()
    {
        var books = new Ledger(Year2026(), StatementChart());

        var sheet = new BalanceSheet(books, ReportPeriod.WholeYear(books.FiscalYear));

        Assert.Equal(
            [
                Heading(StatementCaption.Assets),
                Sum(StatementCaption.Assets, 0m),
                Heading(StatementCaption.EquityAndLiabilities),
                Heading(StatementCaption.Equity),
                Profit(0m),
                Sum(StatementCaption.Equity, 0m),
                Sum(StatementCaption.EquityAndLiabilities, 0m),
            ],
            Rows(sheet.Entries));
    }

    /// <summary>
    /// Books with the test accounts and two accounts of the equity, and as opening balances 2 500 € in the bank and as much
    /// share capital unless others are given.
    /// </summary>
    private static Ledger Books(ChartOfAccounts? chart = null, Dictionary<string, Money>? openingBalances = null) =>
        new(Year2026(), chart ?? StatementChart(), openingBalances: openingBalances ?? Balances((Bank, 2500m), (ShareCapital, -2500m)));

    private static ChartOfAccounts StatementChart() => new(
    [
        .. Accounts(),
        new Account(ShareCapital, "Aktiekapital", AccountType.Equity, line: StatementLine.ShareCapital),
        new Account(RetainedEarnings, "Vinst eller förlust från tidigare år", AccountType.Equity, line: StatementLine.RetainedEarnings),
    ]);

    /// <summary>The chart of <see cref="StatementChart"/>, where one account has no line.</summary>
    private static ChartOfAccounts WithoutLine(string number) => new(StatementChart().Accounts.Select(account =>
        account.Number == number ? new Account(account.Number, account.Name, account.Type, account.IsActive) : account));

    private static IEnumerable<Row> Rows(IEnumerable<StatementEntry> entries) =>
        entries.Select(entry => new Row(entry.Kind, entry.Line, entry.Caption, entry.Amount));

    private static Row OnLine(StatementLine line, decimal euros) => new(StatementEntryKind.Line, line, Caption: null, Euros(euros));

    private static Row Heading(StatementCaption caption) => new(StatementEntryKind.Heading, Line: null, caption, Amount: null);

    private static Row Result(StatementCaption result, decimal euros) => new(StatementEntryKind.Result, Line: null, result, Euros(euros));

    private static Row Sum(StatementCaption heading, decimal euros) => new(StatementEntryKind.Sum, Line: null, heading, Euros(euros));

    private static Row Profit(decimal euros) =>
        new(StatementEntryKind.Profit, Line: null, StatementCaption.ProfitForThePeriod, Euros(euros));

    /// <param name="side">The side of the balance sheet, or null in the income statement.</param>
    private static Row Unassigned(StatementCaption? side, decimal euros) => new(StatementEntryKind.Unassigned, Line: null, side, Euros(euros));

    /// <summary>What a row is and its amount, which is what the tests look at.</summary>
    private sealed record Row(StatementEntryKind Kind, StatementLine? Line, StatementCaption? Caption, Money? Amount);
}
