using System.Windows.Input;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A report page, such as the dagbok: the rows of the books for the days in its period form. Enter or a double-click on
/// a row opens what the row leads to, such as its voucher (see <see cref="IOpenableRow"/>). The page is kept while another
/// part of the books is shown, so that the chosen row is still there when the owner comes back, and it is read again
/// from the file each time it is shown.
/// </summary>
public abstract class ReportViewModel : ObservableObject
{
    private readonly string? _emptyNote;
    private readonly string? _panelHint;

    /// <param name="period">The days that the report shows.</param>
    /// <param name="open">Opens what a row leads to: a voucher on the vouchers page or an account in the huvudbok.</param>
    /// <param name="emptyNote">What the page says when the report has no rows, or null for a report that always has rows.</param>
    /// <param name="panelHint">
    /// What the panel next to the list says while no row is chosen, or null for a report without a panel.
    /// </param>
    protected ReportViewModel(BookkeepingFile file, ReportPeriodForm period, Action<RowTarget> open, string? emptyNote, string? panelHint)
    {
        File = file;
        Period = period;
        _emptyNote = emptyNote;
        _panelHint = panelHint;
        OpenCommand = new RelayCommand(row => open(TargetOf(row)!), row => TargetOf(row) is not null);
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

    /// <summary>Opens what the row that it is given leads to, such as the chosen row of a list or of the panel.</summary>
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

    /// <summary>What a row leads to, or null for a row that leads nowhere, such as the sums.</summary>
    private static RowTarget? TargetOf(object? row) => (row as IOpenableRow)?.Target;
}
