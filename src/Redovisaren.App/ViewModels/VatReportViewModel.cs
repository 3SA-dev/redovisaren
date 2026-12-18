using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Core.Vat;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A voucher behind an amount of the VAT report, with its part of the amount.</summary>
public sealed record VatEntryRow(int VoucherNumber, string Date, string Description, string Amount)
{
    public static VatEntryRow For(VatReportEntry entry) =>
        new(entry.Voucher.Number, DateText.Format(entry.Voucher.Date), entry.Voucher.Description, entry.Amount.ToString());
}

/// <summary>
/// A row of the VAT report: a field of the VAT return, or a VAT account compared with the VAT codes. The panel next to
/// the list shows what the chosen row holds and the vouchers behind its amount.
/// </summary>
/// <param name="Section">The part of the return, or the comparison with the VAT accounts. The page shows it as a heading above its rows.</param>
/// <param name="Name">The field as MinSkatt names it, or the account.</param>
/// <param name="Amount">
/// What to type in the field in MinSkatt, or the difference between the account and the VAT codes. Empty for a field
/// that the program does not fill in.
/// </param>
/// <param name="Explanation">What the amount is made of, or why the field is empty.</param>
/// <param name="Entries">The vouchers behind the amount.</param>
/// <param name="IsTotal">Whether the row holds the tax to pay, which is in bold.</param>
public sealed record VatReportRow(string Section, string Name, string Amount, string Explanation, IReadOnlyList<VatEntryRow> Entries, bool IsTotal = false)
    : ReportRow(VoucherNumber: null, IsTotal)
{
    public bool HasEntries => Entries.Count > 0;

    /// <param name="field">The field and its amount.</param>
    /// <param name="period">The days of the report, which name the rates of the tax on domestic sales.</param>
    public static VatReportRow For(VatReportField field, ReportPeriod period) => new(
        Texts.VatSection(field.Info.Section),
        Texts.VatField(field, period),
        field.Amount?.ToString() ?? "",
        Texts.VatFieldExplanation(field),
        [.. field.Entries.Select(VatEntryRow.For)],
        IsTotal: field.Info.Source == VatFieldSource.OtherFields);

    /// <param name="check">The account compared with the VAT codes.</param>
    /// <param name="chart">The chart of accounts, which names the account.</param>
    public static VatReportRow For(VatAccountCheck check, ChartOfAccounts chart) => new(
        Strings.VatSectionAccountChecks,
        Texts.Account(chart, check.AccountNumber),
        check.Difference.ToString(),
        Texts.VatAccountCheck(check),
        [.. check.Differences.Select(VatEntryRow.For)]);

    /// <summary>
    /// Rows are equal when they show the same, the vouchers included, so that the chosen row is found again when the
    /// report is read again. Without this, a record would compare two lists of the same vouchers as different objects.
    /// </summary>
    public bool Equals(VatReportRow? other) =>
        other is not null
        && base.Equals(other)
        && (Section, Name, Amount, Explanation) == (other.Section, other.Name, other.Amount, other.Explanation)
        && Entries.SequenceEqual(other.Entries);

    public override int GetHashCode() => HashCode.Combine(Section, Name, Amount, Explanation);
}

/// <summary>
/// The VAT report: the fields of the VAT return in MinSkatt for the chosen days, in the order of the return, and the
/// VAT accounts compared with the VAT codes. Choosing a row shows the vouchers behind its amount in the panel next to
/// the list, and Enter or a double-click on one opens it on the vouchers page. The owner types the amounts into
/// MinSkatt; the program sends nothing.
/// </summary>
public sealed class VatReportViewModel : ReportViewModel
{
    private readonly BookkeepingFile _file;

    /// <param name="period">The days of the report, the whole fiscal year to begin with.</param>
    /// <param name="showVoucher">Opens a voucher, by its number, on the vouchers page.</param>
    public VatReportViewModel(BookkeepingFile file, ReportPeriodForm period, Action<int> showVoucher)
        : base(file, period, showVoucher, emptyNote: null)
    {
        _file = file;
    }

    /// <summary>The voucher chosen in the panel, among the vouchers behind the chosen row.</summary>
    public VatEntryRow? SelectedEntry
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>What the panel says while no row is chosen, or null.</summary>
    public string? PanelHint => Selected is null ? Strings.ChooseVatField : null;

    /// <summary>Which vouchers have VAT that the report cannot put in any field, or null when there are none.</summary>
    public string? UnplacedNote
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>That a VAT account differs from the VAT codes, or null when both agree.</summary>
    public string? DifferenceNote
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Enter opens the voucher chosen in the panel, since the rows of the list are fields, not vouchers.</summary>
    protected override int? ChosenVoucher => SelectedEntry?.VoucherNumber;

    protected override IReadOnlyList<ReportRow> ReadRows(IReadOnlyLedger books, ReportPeriod period)
    {
        var report = new VatReport(books, period, _file.Settings().Vat, VatRateTable.Finland);
        UnplacedNote = report.Unplaced.Count > 0
            ? Texts.Format(Strings.VatUnplacedNote, string.Join(", ", report.Unplaced.Select(voucher => voucher.Number)))
            : null;
        DifferenceNote = report.AccountChecks.Any(check => check.Differences.Count > 0) ? Strings.VatAccountsDifferNote : null;
        return
        [
            .. report.Fields.Select(field => VatReportRow.For(field, period)),
            .. report.AccountChecks.Select(check => VatReportRow.For(check, books.Chart)),
        ];
    }

    /// <summary>A voucher chosen in the panel belongs to the row that was chosen, so it is forgotten with it.</summary>
    protected override void OnSelectedChanged()
    {
        SelectedEntry = null;
        OnPropertyChanged(nameof(PanelHint));
    }
}
