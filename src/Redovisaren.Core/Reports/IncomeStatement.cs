using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>
/// The income statement of a period, with the lines of a micro-enterprise's bokslut (docs/regler.md, Bokslut för
/// mikroföretag): each line with the income minus the costs of its accounts in the period, and the results of the formula.
/// Income is above zero and costs below, as in a bokslut. A line without amounts is left out, as the formula says.
/// </summary>
public sealed class IncomeStatement
{
    /// <exception cref="ArgumentException">The period is not within the fiscal year of the books.</exception>
    public IncomeStatement(IReadOnlyLedger ledger, ReportPeriod period)
    {
        // Income is a credit in the books and a cost a debit, so an account's amount is its credits minus its debits.
        var accounts = new StatementAccounts(StatementAccounts.InGeneralLedger(ledger, period)
            .Where(entry => !entry.Account.IsBalanceSheetAccount)
            .Select(entry => (entry.Account, entry.Ledger.Sums.Credit - entry.Ledger.Sums.Debit)));

        var entries = new List<StatementEntry>();
        var sum = Money.Zero;
        foreach (var step in StatementLayout.IncomeStatement)
        {
            var rows = accounts.RowsOn(step.Lines, StatementEntry.TopLevel);

            // The accounts without a line are part of the profit, so they come right before it and change no other result.
            if (step.Result == StatementCaption.ProfitForThePeriod)
            {
                rows = [.. rows, .. accounts.UnassignedRows(side: null, StatementEntry.TopLevel)];
            }

            sum += StatementEntry.Total(rows);
            entries.AddRange(rows);
            entries.Add(StatementEntry.OfResult(step.Result, sum));
        }

        Entries = entries;
        Profit = sum;
    }

    /// <summary>
    /// The rows in the order of the formula, with the three results always there. The accounts without a line are on a
    /// row of their own, of the kind <see cref="StatementEntryKind.Unassigned"/>.
    /// </summary>
    public IReadOnlyList<StatementEntry> Entries { get; }

    /// <summary>Räkenskapsperiodens vinst (förlust): the income minus the costs of every account, also those without a line.</summary>
    public Money Profit { get; }
}
