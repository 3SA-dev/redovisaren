using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The balance sheet: each line of a micro-enterprise's balance sheet with the balances of its accounts at the end of the
/// chosen days, the period's profit or loss in the equity, and the sums of the parts and of Aktiva and Passiva.
/// </summary>
public sealed class BalanceSheetViewModel(BookkeepingFile file, ReportPeriodForm period, Action<string> showAccount)
    : StatementViewModel(file, period, showAccount)
{
    public override string Title => Strings.BalanceSheet;

    public override string SignHint => Strings.BalanceSheetSignHint;

    protected override IReadOnlyList<ReportRow> ReadRows(IReadOnlyLedger books, ReportPeriod period)
    {
        var sheet = new BalanceSheet(books, period);

        // The first date changes nothing in the balance sheet, so the note says which day it shows and why.
        DateNote = Texts.Format(Strings.BalanceSheetDateNote, DateText.Format(sheet.Date), DateText.Format(sheet.ProfitFrom));
        return RowsOf(sheet.Entries, books.Chart, entry => Texts.BalanceSheetExplanation(entry, sheet));
    }
}
