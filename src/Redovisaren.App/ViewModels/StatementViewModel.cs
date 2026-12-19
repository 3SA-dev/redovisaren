using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>An account behind an amount of the income statement or the balance sheet. It opens the account in the huvudbok.</summary>
/// <param name="Number">The account number.</param>
/// <param name="Account">The account as the program shows it, as in "1910 Bankkonto".</param>
/// <param name="Amount">The account's amount, with the statement's sign.</param>
public sealed record StatementAccountRow(string Number, string Account, string Amount) : ReportRow(VoucherNumber: null, IsTotal: false)
{
    public static StatementAccountRow For(StatementAccount account, ChartOfAccounts chart) =>
        new(account.Number, Texts.Account(chart, account.Number), account.Amount.ToString());
}

/// <summary>
/// A row of the income statement or the balance sheet: a line with the accounts on it, a heading, a result or a sum, the
/// period's profit, or the accounts without a line. The panel next to the list shows what the chosen row holds and the
/// accounts behind its amount.
/// </summary>
/// <param name="Entry">The row as the bookkeeping core gives it.</param>
/// <param name="Explanation">What the amount is made of.</param>
/// <param name="Accounts">The accounts behind the amount.</param>
public sealed record StatementRow(StatementEntry Entry, string Explanation, IReadOnlyList<StatementAccountRow> Accounts)
    : ReportRow(VoucherNumber: null, IsTotal: Entry.Kind is StatementEntryKind.Heading or StatementEntryKind.Result or StatementEntryKind.Sum)
{
    /// <summary>The row as the bokslut names it, as in "Kassa och bank" or "Aktiva sammanlagt".</summary>
    public string Name => Texts.StatementEntryName(Entry);

    /// <summary>The row's amount, or empty for a heading.</summary>
    public string Amount => Entry.Amount?.ToString() ?? "";

    /// <summary>How far the page moves the name in: 0, 1 or 2, as in <see cref="StatementEntry.Level"/>.</summary>
    public int Level => Entry.Level;

    public bool HasAccounts => Accounts.Count > 0;

    /// <param name="entry">The row.</param>
    /// <param name="chart">The chart of accounts, which names the accounts.</param>
    /// <param name="explanation">What the row holds.</param>
    public static StatementRow For(StatementEntry entry, ChartOfAccounts chart, string explanation) =>
        new(entry, explanation, [.. entry.Accounts.Select(account => StatementAccountRow.For(account, chart))]);

    /// <summary>The row is the same line, heading, result or sum, also when its amount and its accounts have changed.</summary>
    public override bool IsSameRowAs(ReportRow other) =>
        other is StatementRow row && (row.Entry.Kind, row.Entry.Line, row.Entry.Caption) == (Entry.Kind, Entry.Line, Entry.Caption);
}

/// <summary>
/// The income statement or the balance sheet for the days of the dagbok and the huvudbok, with the lines of a
/// micro-enterprise's bokslut. Choosing a row shows the accounts behind its amount in the panel next to the list, and
/// Enter or a double-click on one shows the account in the huvudbok, where each line opens its voucher.
/// </summary>
/// <param name="showAccount">Shows an account, by its number, in the huvudbok.</param>
public abstract class StatementViewModel(BookkeepingFile file, ReportPeriodForm period, Action<string> showAccount)
    : ReportViewModel(file, period, emptyNote: null)
{
    /// <summary>The page's heading, which also names the list.</summary>
    public abstract string Title { get; }

    /// <summary>What the signs of the amounts mean.</summary>
    public abstract string SignHint { get; }

    /// <summary>Which day the statement shows, when the dates above do not say it, or null.</summary>
    public string? DateNote
    {
        get;
        protected set => SetProperty(ref field, value);
    }

    /// <summary>Which accounts have no line of the bokslut, or null when every account has one.</summary>
    public string? UnassignedNote
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>What the panel says while no row is chosen, or null.</summary>
    public string? PanelHint => Selected is null ? Strings.ChooseStatementRow : null;

    /// <summary>The rows of a statement, after saying which of its accounts have no line.</summary>
    /// <param name="entries">The statement's rows.</param>
    /// <param name="chart">The chart of accounts, which names the accounts.</param>
    /// <param name="explain">What a row holds.</param>
    protected IReadOnlyList<ReportRow> RowsOf(IReadOnlyList<StatementEntry> entries, ChartOfAccounts chart, Func<StatementEntry, string> explain)
    {
        UnassignedNote = Texts.StatementUnassigned(entries
            .Where(entry => entry.Kind == StatementEntryKind.Unassigned)
            .SelectMany(entry => entry.Accounts)
            .Select(account => account.Number)
            .Order(StringComparer.Ordinal));
        return [.. entries.Select(entry => StatementRow.For(entry, chart, explain(entry)))];
    }

    /// <summary>An account in the panel leads to the huvudbok. The rows of the statement itself lead nowhere.</summary>
    protected override bool CanOpen(ReportRow row) => row is StatementAccountRow;

    protected override void Open(ReportRow row)
    {
        if (row is StatementAccountRow account)
        {
            showAccount(account.Number);
        }
    }

    /// <summary>The panel's hint is there only while no row is chosen.</summary>
    protected override void OnSelectedChanged() => OnPropertyChanged(nameof(PanelHint));
}
