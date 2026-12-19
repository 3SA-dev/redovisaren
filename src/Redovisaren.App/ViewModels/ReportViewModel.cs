using System.Windows.Input;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A row of a report. A row that belongs to a voucher, such as a line of it, opens the voucher in a report of vouchers.</summary>
/// <param name="VoucherNumber">The voucher that the row opens, or null for a row that opens none, such as the sums.</param>
/// <param name="IsTotal">Whether the row is in bold: a row with sums or a balance at the end, or a heading of a bokslut.</param>
public abstract record ReportRow(int? VoucherNumber, bool IsTotal)
{
    /// <summary>
    /// Whether this row is <paramref name="other"/>, a row of an earlier read of the report, so that the chosen row
    /// stays chosen. Rows are the same when they show the same, unless the report says what else makes them the same.
    /// </summary>
    public virtual bool IsSameRowAs(ReportRow other) => Equals(other);
}

/// <summary>
/// A report page, such as the dagbok: the rows of the books for the days in its period form. Enter or a double-click on
/// a row opens what the row leads to, such as its voucher. The page is kept while another part of the books is shown, so
/// that the chosen row is still there when the owner comes back, and it is read again from the file each time it is
/// shown.
/// </summary>
public abstract class ReportViewModel : ObservableObject
{
    private readonly string? _emptyNote;
    private readonly string? _panelHint;

    /// <param name="period">The days that the report shows.</param>
    /// <param name="emptyNote">What the page says when the report has no rows, or null for a report that always has rows.</param>
    /// <param name="panelHint">
    /// What the panel next to the list says while no row is chosen, or null for a report without a panel.
    /// </param>
    protected ReportViewModel(BookkeepingFile file, ReportPeriodForm period, string? emptyNote, string? panelHint)
    {
        File = file;
        Period = period;
        _emptyNote = emptyNote;
        _panelHint = panelHint;
        OpenCommand = new RelayCommand(row => Open((ReportRow)row!), row => row is ReportRow reportRow && CanOpen(reportRow));
    }

    public ReportPeriodForm Period { get; }

    /// <summary>The bookkeeping file that the report is read from.</summary>
    protected BookkeepingFile File { get; }

    public IReadOnlyList<ReportRow> Rows
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(EmptyNote));
            }
        }
    } = [];

    public ReportRow? Selected
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(PanelHint));
            }
        }
    }

    /// <summary>A sentence instead of the rows when the report has none, or null.</summary>
    public string? EmptyNote => Rows.Count == 0 ? _emptyNote : null;

    /// <summary>What the panel next to the list says while no row is chosen, or null.</summary>
    public string? PanelHint => Selected is null ? _panelHint : null;

    /// <summary>Opens what the row that it is given leads to, such as the chosen row of a list.</summary>
    public ICommand OpenCommand { get; }

    /// <summary>
    /// Reads the report from the file again, for example after a voucher is booked. The chosen row stays chosen while
    /// the report still has it.
    /// </summary>
    public void Refresh()
    {
        var chosen = Selected;
        Rows = ReadRows(File.Ledger(Period.Year), Period.Period);
        Selected = chosen is null ? null : Rows.FirstOrDefault(row => row.IsSameRowAs(chosen));
    }

    /// <summary>The report's rows.</summary>
    /// <param name="books">The books of the fiscal year, as they are in the file now.</param>
    /// <param name="period">The days to show.</param>
    protected abstract IReadOnlyList<ReportRow> ReadRows(IReadOnlyLedger books, ReportPeriod period);

    /// <summary>Whether a row leads somewhere. A row of sums leads nowhere.</summary>
    protected abstract bool CanOpen(ReportRow row);

    /// <summary>Opens what a row leads to. Called only for a row that <see cref="CanOpen"/> lets through.</summary>
    protected abstract void Open(ReportRow row);
}

/// <summary>A report whose rows open their vouchers on the vouchers page: the dagbok, the huvudbok and the VAT report.</summary>
/// <param name="showVoucher">Opens a voucher, by its number, on the vouchers page.</param>
public abstract class VoucherReportViewModel(
    BookkeepingFile file, ReportPeriodForm period, Action<int> showVoucher, string? emptyNote, string? panelHint)
    : ReportViewModel(file, period, emptyNote, panelHint)
{
    protected override bool CanOpen(ReportRow row) => row.VoucherNumber is not null;

    protected override void Open(ReportRow row)
    {
        if (row.VoucherNumber is { } number)
        {
            showVoucher(number);
        }
    }
}
