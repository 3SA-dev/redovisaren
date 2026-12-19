namespace Redovisaren.App.ViewModels;

/// <summary>A row of a report's list.</summary>
/// <param name="IsTotal">Whether the row is in bold: a row with sums or a balance at the end, or a heading of a bokslut.</param>
public abstract record ReportRow(bool IsTotal)
{
    /// <summary>
    /// Whether this row is <paramref name="other"/>, a row of an earlier read of the report, so that the chosen row
    /// stays chosen. Rows are the same when they show the same, unless the report says what else makes them the same.
    /// </summary>
    public virtual bool IsSameRowAs(ReportRow other) => Equals(other);
}
