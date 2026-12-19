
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
