using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A row of the dagbok: a line of a voucher, or the sums of the days at the end.</summary>
/// <param name="VoucherNumber">The voucher that the line is on, or null for the sums.</param>
/// <param name="IsFirstLine">
/// Whether the row starts a voucher, or holds the sums. A line above such a row sets it apart from the rows before.
/// </param>
/// <param name="Date">The voucher's date, on its first line only.</param>
/// <param name="Description">The voucher's description, on its first line only.</param>
/// <param name="Line">The account and the amount, or "Summa" and the sums.</param>
public sealed record JournalRow(int? VoucherNumber, bool IsFirstLine, string? Date, string? Description, LineRow Line)
    : ReportRow(IsTotal: VoucherNumber is null), IOpenableRow
{
    /// <summary>The voucher that the line is on.</summary>
    public RowTarget? Target => VoucherNumber is { } number ? new VoucherTarget(number) : null;

    /// <summary>The voucher's number, on its first line only.</summary>
    public int? Number => IsFirstLine ? VoucherNumber : null;

    /// <summary>The rows of a voucher: one for each line, with the voucher's number, date and description on the first.</summary>
    public static IEnumerable<JournalRow> For(Voucher voucher, ChartOfAccounts chart) =>
        LineRow.For(voucher.Lines, chart).Select((line, index) => index == 0
            ? new JournalRow(voucher.Number, IsFirstLine: true, DateText.Format(voucher.Date), voucher.Description, line)
            : new JournalRow(voucher.Number, IsFirstLine: false, Date: null, Description: null, line));

    /// <summary>The row of the sums of the debits and the credits.</summary>
    public static JournalRow Sums((Money Debit, Money Credit) sums) =>
        new(VoucherNumber: null, IsFirstLine: true, Date: null, Description: null, new LineRow(Strings.TotalRow, sums.Debit.ToString(), sums.Credit.ToString()));
}

/// <summary>
/// The dagbok: the vouchers of the chosen days in the order of their dates, each line of a voucher on a row of its
/// own, and the sums of the debits and the credits at the end.
/// </summary>
public sealed class JournalViewModel(BookkeepingFile file, ReportPeriodForm period, Action<RowTarget> open)
    : ReportViewModel(file, period, open, Strings.NoVouchersInPeriod, panelHint: null)
{
    protected override IReadOnlyList<ReportRow> ReadRows(IReadOnlyLedger books, ReportPeriod period)
    {
        var journal = new Journal(books, period);
        return journal.Vouchers.Count == 0
            ? []
            : [.. journal.Vouchers.SelectMany(voucher => JournalRow.For(voucher, books.Chart)), JournalRow.Sums(journal.Sums)];
    }
}
