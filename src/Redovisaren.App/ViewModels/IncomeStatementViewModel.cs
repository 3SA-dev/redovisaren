using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The income statement: each line of a micro-enterprise's income statement with the income minus the costs of its
/// accounts on the chosen days, and the results of the formula, the last of which is the period's profit or loss.
/// </summary>
public sealed class IncomeStatementViewModel(BookkeepingFile file, ReportPeriodForm period, Action<string> showAccount)
    : StatementViewModel(file, period, showAccount)
{
    public override string Title => Strings.IncomeStatement;

    public override string SignHint => Strings.IncomeStatementSignHint;

    protected override IReadOnlyList<ReportRow> ReadRows(IReadOnlyLedger books, ReportPeriod period)
    {
        return RowsOf(new IncomeStatement(books, period).Entries, books.Chart, Texts.IncomeStatementExplanation);
    }
}
