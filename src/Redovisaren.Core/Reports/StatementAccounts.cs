using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>
/// The accounts of a statement that have an amount, by the line that each is put on, and the rows they make. The accounts
/// keep the order they are given in.
/// </summary>
internal sealed class StatementAccounts
{
    private readonly ILookup<StatementLine?, StatementAccount> _byLine;

    /// <param name="balances">Accounts of the chart, each with its debits minus its credits.</param>
    public StatementAccounts(IEnumerable<(Account Account, Money Balance)> balances) =>
        _byLine = balances
            .Select(entry => (entry.Account, Amount: AmountShown(entry.Account, entry.Balance)))
            .Where(entry => !entry.Amount.IsZero)
            .ToLookup(entry => entry.Account.Line, entry => new StatementAccount(entry.Account.Number, entry.Amount));

    /// <summary>A row for each of the lines that has accounts, in the order of the lines.</summary>
    /// <param name="lines">The lines, in the order of the formula.</param>
    /// <param name="level">How deep the rows are in the formula, as in <see cref="StatementEntry.Level"/>.</param>
    public IReadOnlyList<StatementEntry> RowsOn(IEnumerable<StatementLine> lines, int level) =>
        [.. lines.Where(line => _byLine.Contains(line)).Select(line => StatementEntry.OfLine(line, [.. _byLine[line]], level))];

    /// <summary>The row of the accounts that have no line, or no row when every account has one.</summary>
    /// <param name="side">The side of the balance sheet that the accounts are on, or null in the income statement.</param>
    /// <param name="level">How deep the row is in the formula, as in <see cref="StatementEntry.Level"/>.</param>
    public IReadOnlyList<StatementEntry> UnassignedRows(StatementCaption? side, int level) =>
        _byLine.Contains(null) ? [StatementEntry.OfUnassigned([.. _byLine[null]], side, level)] : [];

    /// <summary>
    /// An account's amount as a bokslut shows it. An asset is a debit balance, and equity, a liability and an income a
    /// credit balance, which the statements show above zero. A cost, a debit balance, then comes out below zero, as the
    /// formula of the income statement subtracts it.
    /// </summary>
    private static Money AmountShown(Account account, Money balance) => account.Type == AccountType.Asset ? balance : -balance;

    /// <summary>
    /// Each account in the huvudbok of a period, with the account itself. The books use only accounts of their chart, so
    /// every account of the huvudbok is in it.
    /// </summary>
    public static IEnumerable<(Account Account, LedgerAccount Ledger)> InGeneralLedger(IReadOnlyLedger ledger, ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return new GeneralLedger(ledger, period).Accounts.Select(entry => ledger.Chart.TryGet(entry.Number, out var account)
            ? (account, entry)
            : throw new InvalidOperationException($"Account {entry.Number} is booked but not in the chart."));
    }
}
