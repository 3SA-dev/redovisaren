using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>
/// The balance sheet at the end of a period, with the lines of a micro-enterprise's bokslut (docs/regler.md, Bokslut för
/// mikroföretag): each line with the balances of its accounts, the period's profit in the equity, and the sums of the
/// parts and of the two sides. Assets, equity and liabilities are above zero, and a loss below. A line or a part without
/// amounts is left out, as the formula says, but the equity always has the period's profit.
/// </summary>
/// <remarks>
/// The profit is that of the income statement from the start of the fiscal year, also when the period starts later, since
/// the balances at the end of the period hold all of it. The profits of earlier years are in the opening balances, on the
/// account of the retained earnings, so a loss from earlier years is carried on from them. The two sides are always equal,
/// since every voucher and the opening balances balance, and only the accounts of the balance sheet have opening balances.
/// </remarks>
public sealed class BalanceSheet
{
    /// <exception cref="ArgumentException">The period is not within the fiscal year of the books.</exception>
    public BalanceSheet(IReadOnlyLedger ledger, ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(period);
        var accounts = StatementAccounts.InGeneralLedger(ledger, period).ToList();
        Date = period.End;
        ProfitFrom = ledger.FiscalYear.Start;
        Profit = new IncomeStatement(ledger, new ReportPeriod(ledger.FiscalYear, ProfitFrom, Date)).Profit;

        // An asset is a debit balance, and equity and a liability a credit balance, which a balance sheet shows above zero.
        var assets = new StatementAccounts(accounts
            .Where(entry => entry.Account.Type == AccountType.Asset)
            .Select(entry => (entry.Account, entry.Ledger.ClosingBalance)));
        var equityAndLiabilities = new StatementAccounts(accounts
            .Where(entry => entry.Account.Type is AccountType.Equity or AccountType.Liability)
            .Select(entry => (entry.Account, -entry.Ledger.ClosingBalance)));

        var entries = new List<StatementEntry> { StatementEntry.Heading(StatementCaption.Assets, StatementEntry.TopLevel) };
        var assetSum = Money.Zero;
        foreach (var part in StatementLayout.Assets)
        {
            assetSum += AddPart(entries, part.Caption, LinesOf(part, assets));
        }

        assetSum += AddPart(entries, caption: null, assets.UnassignedRows(StatementCaption.Assets, StatementEntry.PartLevel));
        entries.Add(StatementEntry.OfSum(StatementCaption.Assets, assetSum, StatementEntry.TopLevel));

        entries.Add(StatementEntry.Heading(StatementCaption.EquityAndLiabilities, StatementEntry.TopLevel));
        var equity = StatementLayout.Equity;
        var equityAndLiabilitySum = AddPart(
            entries, equity.Caption, [.. LinesOf(equity, equityAndLiabilities), StatementEntry.OfProfit(Profit)]);
        foreach (var part in StatementLayout.Liabilities)
        {
            equityAndLiabilitySum += AddPart(entries, part.Caption, LinesOf(part, equityAndLiabilities));
        }

        equityAndLiabilitySum += AddPart(
            entries,
            caption: null,
            equityAndLiabilities.UnassignedRows(StatementCaption.EquityAndLiabilities, StatementEntry.PartLevel));
        entries.Add(StatementEntry.OfSum(StatementCaption.EquityAndLiabilities, equityAndLiabilitySum, StatementEntry.TopLevel));

        Entries = entries;
        TotalAssets = assetSum;
        TotalEquityAndLiabilities = equityAndLiabilitySum;
    }

    /// <summary>The day whose end the balance sheet shows: the last day of the period.</summary>
    public DateOnly Date { get; }

    /// <summary>The first day of the period's profit: the start of the fiscal year.</summary>
    public DateOnly ProfitFrom { get; }

    /// <summary>Räkenskapsperiodens vinst (förlust) from <see cref="ProfitFrom"/> to <see cref="Date"/>.</summary>
    public Money Profit { get; }

    /// <summary>Aktiva sammanlagt.</summary>
    public Money TotalAssets { get; }

    /// <summary>Passiva sammanlagt: the equity with the period's profit, and the liabilities.</summary>
    public Money TotalEquityAndLiabilities { get; }

    /// <summary>
    /// The rows in the order of the formula. The accounts without a line are on a row of their own on each side, of the
    /// kind <see cref="StatementEntryKind.Unassigned"/>.
    /// </summary>
    public IReadOnlyList<StatementEntry> Entries { get; }

    /// <summary>The rows of a part's lines that have accounts: under the part's heading, or on their own in a part without one.</summary>
    private static IReadOnlyList<StatementEntry> LinesOf(BalanceSheetPart part, StatementAccounts accounts) =>
        accounts.RowsOn(part.Lines, part.Caption is null ? StatementEntry.PartLevel : StatementEntry.LineLevel);

    /// <summary>
    /// Adds the rows of a part, if it has any: under its heading and summed up after them, or on their own in a part
    /// without a heading.
    /// </summary>
    /// <returns>The sum of the rows, zero for a part that is left out.</returns>
    private static Money AddPart(List<StatementEntry> entries, StatementCaption? caption, IReadOnlyList<StatementEntry> rows)
    {
        var sum = StatementEntry.Total(rows);
        if (rows.Count > 0 && caption is { } heading)
        {
            entries.Add(StatementEntry.Heading(heading, StatementEntry.PartLevel));
            entries.AddRange(rows);
            entries.Add(StatementEntry.OfSum(heading, sum, StatementEntry.PartLevel));
        }
        else
        {
            entries.AddRange(rows);
        }

        return sum;
    }
}
