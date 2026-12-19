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

    /// <summary>The <see cref="Level"/> of every row of the income statement, and of Aktiva, Passiva and their sums.</summary>
    public const int TopLevel = 0;

    /// <summary>
    /// The <see cref="Level"/> of a part of the balance sheet, such as Eget kapital, and of the lines of a part without a
    /// heading.
    /// </summary>
    public const int PartLevel = 1;

    /// <summary>The <see cref="Level"/> of a line under the heading of a part of the balance sheet.</summary>
    public const int LineLevel = 2;

    /// <summary>
    /// How deep the row is in the formula: <see cref="TopLevel"/>, <see cref="PartLevel"/> or <see cref="LineLevel"/>.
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
        new(StatementEntryKind.Profit, LineLevel, line: null, StatementCaption.ProfitForThePeriod, profit, accounts: []);

    /// <param name="side">The side of the balance sheet that the accounts are on, or null in the income statement.</param>
    internal static StatementEntry OfUnassigned(IReadOnlyList<StatementAccount> accounts, StatementCaption? side, int level) =>
        new(StatementEntryKind.Unassigned, level, line: null, side, Total(accounts), accounts);

    internal static StatementEntry OfResult(StatementCaption result, Money sum) =>
        new(StatementEntryKind.Result, TopLevel, line: null, result, sum, accounts: []);

    /// <param name="heading">The heading whose rows the sum adds up.</param>
    internal static StatementEntry OfSum(StatementCaption heading, Money sum, int level) =>
        new(StatementEntryKind.Sum, level, line: null, heading, sum, accounts: []);

    /// <summary>The sum of some accounts' amounts.</summary>
    internal static Money Total(IEnumerable<StatementAccount> accounts) => Money.Sum(accounts.Select(account => account.Amount));

    /// <summary>The sum of some rows' amounts, where a heading counts as zero.</summary>
    internal static Money Total(IEnumerable<StatementEntry> rows) => Money.Sum(rows.Select(row => row.Amount ?? Money.Zero));
}
