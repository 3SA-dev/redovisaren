using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;

namespace Redovisaren.App;

// The lines, results and rows of the income statement and the balance sheet.
public static partial class Texts
{
    /// <summary>A line of the bokslut, as the formula of a micro-enterprise's bokslut names it.</summary>
    public static string LineName(StatementLine line) => line switch
    {
        StatementLine.NetTurnover => Strings.StatementLineNetTurnover,
        StatementLine.ChangeInInventories => Strings.StatementLineChangeInInventories,
        StatementLine.WorkForOwnUse => Strings.StatementLineWorkForOwnUse,
        StatementLine.OtherOperatingIncome => Strings.StatementLineOtherOperatingIncome,
        StatementLine.MaterialsAndServices => Strings.StatementLineMaterialsAndServices,
        StatementLine.PersonnelExpenses => Strings.StatementLinePersonnelExpenses,
        StatementLine.DepreciationAndImpairment => Strings.StatementLineDepreciationAndImpairment,
        StatementLine.OtherOperatingExpenses => Strings.StatementLineOtherOperatingExpenses,
        StatementLine.FinancialIncomeAndExpenses => Strings.StatementLineFinancialIncomeAndExpenses,
        StatementLine.Appropriations => Strings.StatementLineAppropriations,
        StatementLine.IncomeTax => Strings.StatementLineIncomeTax,
        StatementLine.OtherDirectTaxes => Strings.StatementLineOtherDirectTaxes,
        StatementLine.IntangibleAssets => Strings.StatementLineIntangibleAssets,
        StatementLine.TangibleAssets => Strings.StatementLineTangibleAssets,
        StatementLine.Investments => Strings.StatementLineInvestments,
        StatementLine.Inventories => Strings.StatementLineInventories,
        StatementLine.Receivables => Strings.StatementLineReceivables,
        StatementLine.Securities => Strings.StatementLineSecurities,
        StatementLine.CashAndBank => Strings.StatementLineCashAndBank,
        StatementLine.ShareCapital => Strings.StatementLineShareCapital,
        StatementLine.SharePremiumFund => Strings.StatementLineSharePremiumFund,
        StatementLine.RevaluationFund => Strings.StatementLineRevaluationFund,
        StatementLine.OtherFunds => Strings.StatementLineOtherFunds,
        StatementLine.RetainedEarnings => Strings.StatementLineRetainedEarnings,
        StatementLine.AccumulatedAppropriations => Strings.StatementLineAccumulatedAppropriations,
        StatementLine.Provisions => Strings.StatementLineProvisions,
        StatementLine.LongTermLiabilities => Strings.StatementLineLongTermLiabilities,
        StatementLine.ShortTermLiabilities => Strings.StatementLineShortTermLiabilities,
        _ => throw new ArgumentOutOfRangeException(nameof(line)),
    };

    /// <summary>A result of the income statement or a heading of the balance sheet, as the formula names it.</summary>
    public static string CaptionName(StatementCaption caption) => caption switch
    {
        StatementCaption.OperatingProfit => Strings.StatementCaptionOperatingProfit,
        StatementCaption.ProfitBeforeAppropriationsAndTaxes => Strings.StatementCaptionProfitBeforeAppropriationsAndTaxes,
        StatementCaption.ProfitForThePeriod => Strings.StatementCaptionProfitForThePeriod,
        StatementCaption.Assets => Strings.StatementCaptionAssets,
        StatementCaption.NonCurrentAssets => Strings.StatementCaptionNonCurrentAssets,
        StatementCaption.CurrentAssets => Strings.StatementCaptionCurrentAssets,
        StatementCaption.EquityAndLiabilities => Strings.StatementCaptionEquityAndLiabilities,
        StatementCaption.Equity => Strings.StatementCaptionEquity,
        StatementCaption.Liabilities => Strings.StatementCaptionLiabilities,
        _ => throw new ArgumentOutOfRangeException(nameof(caption)),
    };

    /// <summary>
    /// The name of a row of the income statement or the balance sheet: its line, result or heading, a sum as in "Aktiva
    /// sammanlagt", or the row of the accounts without a line.
    /// </summary>
    public static string StatementEntryName(StatementEntry entry) => entry switch
    {
        { Kind: StatementEntryKind.Line, Line: { } line } => LineName(line),
        { Kind: StatementEntryKind.Heading or StatementEntryKind.Result or StatementEntryKind.Profit, Caption: { } caption } => CaptionName(caption),
        { Kind: StatementEntryKind.Sum, Caption: { } heading } => Format(Strings.StatementSum, CaptionName(heading)),
        { Kind: StatementEntryKind.Unassigned } => Strings.StatementUnassignedRow,
        _ => throw new ArgumentOutOfRangeException(nameof(entry)),
    };

    /// <summary>What a row of the income statement holds.</summary>
    public static string IncomeStatementExplanation(StatementEntry entry) => entry.Kind switch
    {
        StatementEntryKind.Line => Strings.IncomeStatementLineExplanation,
        StatementEntryKind.Unassigned => Strings.StatementUnassignedExplanation,
        StatementEntryKind.Result => Strings.IncomeStatementResultExplanation,
        _ => throw new ArgumentOutOfRangeException(nameof(entry)),
    };

    /// <summary>What a row of the balance sheet holds.</summary>
    /// <param name="entry">The row.</param>
    /// <param name="sheet">The balance sheet, whose days of the period's profit the row of the profit names.</param>
    public static string BalanceSheetExplanation(StatementEntry entry, BalanceSheet sheet) => entry switch
    {
        { Kind: StatementEntryKind.Heading } => Strings.BalanceSheetHeadingExplanation,
        { Kind: StatementEntryKind.Line } => Strings.BalanceSheetLineExplanation,
        { Kind: StatementEntryKind.Profit } => Format(Strings.BalanceSheetProfitExplanation, Period(sheet.ProfitFrom, sheet.Date)),
        { Kind: StatementEntryKind.Unassigned } => Strings.StatementUnassignedExplanation,
        { Kind: StatementEntryKind.Sum, Caption: { } heading } => Format(Strings.BalanceSheetSumExplanation, CaptionName(heading)),
        _ => throw new ArgumentOutOfRangeException(nameof(entry)),
    };

    /// <summary>Which accounts have no line of the bokslut, by their numbers, or null when every account has one.</summary>
    public static string? StatementUnassigned(IEnumerable<string> numbers) => NumberSentence(Strings.StatementUnassignedNote, numbers);
}
