using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>What a row of the income statement or the balance sheet is.</summary>
public enum StatementEntryKind
{
    /// <summary>The heading of Aktiva, Passiva or a part of them, such as Bestående aktiva. It has no amount.</summary>
    Heading,

    /// <summary>A line of the formula, with the accounts on it.</summary>
    Line,

    /// <summary>The period's profit in the equity of the balance sheet, worked out from the income statement.</summary>
    Profit,

    /// <summary>The accounts that have no line, so that the rows still add up to the sums (CLAUDE.md rule 14).</summary>
    Unassigned,

    /// <summary>A result of the income statement, such as Rörelsevinst (-förlust): the lines before it added up.</summary>
    Result,

    /// <summary>The sum of the rows under a heading of the balance sheet, as in Aktiva sammanlagt.</summary>
    Sum,
}

/// <summary>An account's amount on a row of the income statement or the balance sheet, with the statement's sign.</summary>
/// <param name="Number">The account number.</param>
/// <param name="Amount">The amount. A bokslut shows income, assets, equity and liabilities above zero, and costs below.</param>
public sealed record StatementAccount(string Number, Money Amount);

/// <summary>A row of the income statement or the balance sheet, in the order of the formula.</summary>
public sealed record StatementEntry
{
    private StatementEntry(
        StatementEntryKind kind, int level, StatementLine? line, StatementCaption? caption, Money? amount, IReadOnlyList<StatementAccount> accounts)
    {
        Kind = kind;
        Level = level;
        Line = line;
        Caption = caption;
        Amount = amount;
        Accounts = accounts;
    }

    public StatementEntryKind Kind { get; }

    /// <summary>
    /// How deep the row is in the formula: 0 for every row of the income statement and for Aktiva, Passiva and their sums,
    /// 1 for the parts of the balance sheet, and 2 for the lines under the heading of a part.
    /// </summary>
    public int Level { get; }

    /// <summary>The line, for a row of the kind <see cref="StatementEntryKind.Line"/>; otherwise null.</summary>
    public StatementLine? Line { get; }

    /// <summary>
    /// The heading, the result or the heading whose rows the sum adds up, <see cref="StatementCaption.ProfitForThePeriod"/>
    /// for the period's profit, and for the accounts without a line in the balance sheet the side they are on. Null for a
    /// line and for the accounts without a line in the income statement.
    /// </summary>
    public StatementCaption? Caption { get; }

    /// <summary>The row's amount with the statement's sign, or null for a heading.</summary>
    public Money? Amount { get; }

    /// <summary>The accounts behind the amount, by account number: those on the line, or those without a line.</summary>
    public IReadOnlyList<StatementAccount> Accounts { get; }

    internal static StatementEntry Heading(StatementCaption caption, int level) =>
        new(StatementEntryKind.Heading, level, line: null, caption, amount: null, accounts: []);

    internal static StatementEntry OfLine(StatementLine line, IReadOnlyList<StatementAccount> accounts, int level) =>
        new(StatementEntryKind.Line, level, line, caption: null, Total(accounts), accounts);

    /// <summary>The period's profit, which is always a row under the heading of the equity.</summary>
    internal static StatementEntry OfProfit(Money profit) =>
        new(StatementEntryKind.Profit, level: 2, line: null, StatementCaption.ProfitForThePeriod, profit, accounts: []);

    /// <param name="side">The side of the balance sheet that the accounts are on, or null in the income statement.</param>
    internal static StatementEntry OfUnassigned(IReadOnlyList<StatementAccount> accounts, StatementCaption? side, int level) =>
        new(StatementEntryKind.Unassigned, level, line: null, side, Total(accounts), accounts);

    internal static StatementEntry OfResult(StatementCaption result, Money sum) =>
        new(StatementEntryKind.Result, level: 0, line: null, result, sum, accounts: []);

    /// <param name="heading">The heading whose rows the sum adds up.</param>
    internal static StatementEntry OfSum(StatementCaption heading, Money sum, int level) =>
        new(StatementEntryKind.Sum, level, line: null, heading, sum, accounts: []);

    /// <summary>The sum of some accounts' amounts.</summary>
    internal static Money Total(IEnumerable<StatementAccount> accounts) => Money.Sum(accounts.Select(account => account.Amount));

    /// <summary>The sum of some rows' amounts, where a heading counts as zero.</summary>
    internal static Money Total(IEnumerable<StatementEntry> rows) => Money.Sum(rows.Select(row => row.Amount ?? Money.Zero));
}

/// <summary>
/// The accounts of a statement that have an amount, by the line that each is put on, and the rows they make. The accounts
/// keep the order they are given in.
/// </summary>
internal sealed class StatementAccounts
{
    private readonly ILookup<StatementLine?, StatementAccount> _byLine;

    /// <param name="amounts">Accounts of the chart, each with its amount with the statement's sign.</param>
    public StatementAccounts(IEnumerable<(Account Account, Money Amount)> amounts) =>
        _byLine = amounts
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
