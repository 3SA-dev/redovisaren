namespace Redovisaren.Core.Accounting;

/// <summary>
/// A line of a micro-enterprise's income statement or balance sheet that accounts are put on. The owner chooses the line
/// of each account in the chart of accounts. The lines and their order come from förordning 1753/2015 (docs/regler.md,
/// Bokslut för mikroföretag). The file stores the names, so a name must never change.
/// </summary>
public enum StatementLine
{
    /// <summary>Omsättning.</summary>
    NetTurnover,

    /// <summary>Förändring av lager av färdiga varor och varor under tillverkning.</summary>
    ChangeInInventories,

    /// <summary>Tillverkning för eget bruk.</summary>
    WorkForOwnUse,

    /// <summary>Övriga rörelseintäkter.</summary>
    OtherOperatingIncome,

    /// <summary>Material och tjänster.</summary>
    MaterialsAndServices,

    /// <summary>Personalkostnader.</summary>
    PersonnelExpenses,

    /// <summary>Avskrivningar och nedskrivningar.</summary>
    DepreciationAndImpairment,

    /// <summary>Övriga rörelsekostnader.</summary>
    OtherOperatingExpenses,

    /// <summary>Finansiella intäkter och kostnader.</summary>
    FinancialIncomeAndExpenses,

    /// <summary>Bokslutsdispositioner.</summary>
    Appropriations,

    /// <summary>Inkomstskatt.</summary>
    IncomeTax,

    /// <summary>Övriga direkta skatter.</summary>
    OtherDirectTaxes,

    /// <summary>Immateriella tillgångar.</summary>
    IntangibleAssets,

    /// <summary>Materiella tillgångar.</summary>
    TangibleAssets,

    /// <summary>Placeringar.</summary>
    Investments,

    /// <summary>Omsättningstillgångar.</summary>
    Inventories,

    /// <summary>Fordringar.</summary>
    Receivables,

    /// <summary>Finansiella värdepapper.</summary>
    Securities,

    /// <summary>Kassa och bank.</summary>
    CashAndBank,

    /// <summary>Aktiekapital.</summary>
    ShareCapital,

    /// <summary>Överkursfond.</summary>
    SharePremiumFund,

    /// <summary>Uppskrivningsfond.</summary>
    RevaluationFund,

    /// <summary>Övriga fonder, such as the fond för inbetalt fritt eget kapital.</summary>
    OtherFunds,

    /// <summary>Balanserad vinst (förlust) från tidigare räkenskapsperioder.</summary>
    RetainedEarnings,

    /// <summary>Ackumulerade bokslutsdispositioner.</summary>
    AccumulatedAppropriations,

    /// <summary>Avsättningar.</summary>
    Provisions,

    /// <summary>Främmande kapital that falls due after more than a year.</summary>
    LongTermLiabilities,

    /// <summary>Främmande kapital that falls due within a year, whose amount a micro-enterprise shows on its own.</summary>
    ShortTermLiabilities,
}

/// <summary>The results of the income statement and the headings of the balance sheet, which no account is put on.</summary>
public enum StatementCaption
{
    /// <summary>Rörelsevinst (-förlust).</summary>
    OperatingProfit,

    /// <summary>Vinst (förlust) före bokslutsdispositioner och skatter.</summary>
    ProfitBeforeAppropriationsAndTaxes,

    /// <summary>Räkenskapsperiodens vinst (förlust), in the income statement and in the equity of the balance sheet.</summary>
    ProfitForThePeriod,

    /// <summary>Aktiva.</summary>
    Assets,

    /// <summary>Bestående aktiva.</summary>
    NonCurrentAssets,

    /// <summary>Rörliga aktiva.</summary>
    CurrentAssets,

    /// <summary>Passiva.</summary>
    EquityAndLiabilities,

    /// <summary>Eget kapital.</summary>
    Equity,

    /// <summary>Främmande kapital.</summary>
    Liabilities,
}

/// <summary>Lines of the income statement and the result after them, which adds up every line before it.</summary>
/// <param name="Lines">The lines, in the order of the formula.</param>
/// <param name="Result">The result after the lines.</param>
public sealed record IncomeStatementStep(IReadOnlyList<StatementLine> Lines, StatementCaption Result);

/// <summary>A part of the balance sheet: lines under a heading, summed up under them, or a single line with neither.</summary>
/// <param name="Caption">The heading, which also names the sum, or null for a part that is a single line.</param>
/// <param name="Lines">The lines, in the order of the formula.</param>
public sealed record BalanceSheetPart(StatementCaption? Caption, IReadOnlyList<StatementLine> Lines);

/// <summary>
/// The formulas of a micro-enterprise's income statement and balance sheet (förordning 1753/2015, checked 19.12.2026; see
/// docs/regler.md, Bokslut för mikroföretag), and the lines that an account of each type can be put on.
/// </summary>
public static class StatementLayout
{
    /// <summary>
    /// The income statement by type of cost (bilaga I), without the sub-items marked with letters, which a micro-enterprise
    /// may leave out (4 kap. 1 §).
    /// </summary>
    public static IReadOnlyList<IncomeStatementStep> IncomeStatement { get; } =
    [
        new(
            [
                StatementLine.NetTurnover,
                StatementLine.ChangeInInventories,
                StatementLine.WorkForOwnUse,
                StatementLine.OtherOperatingIncome,
                StatementLine.MaterialsAndServices,
                StatementLine.PersonnelExpenses,
                StatementLine.DepreciationAndImpairment,
                StatementLine.OtherOperatingExpenses,
            ],
            StatementCaption.OperatingProfit),
        new([StatementLine.FinancialIncomeAndExpenses], StatementCaption.ProfitBeforeAppropriationsAndTaxes),
        new([StatementLine.Appropriations, StatementLine.IncomeTax, StatementLine.OtherDirectTaxes], StatementCaption.ProfitForThePeriod),
    ];

    /// <summary>The parts of the assets that a micro-enterprise shows (4 kap. 2 §).</summary>
    public static IReadOnlyList<BalanceSheetPart> Assets { get; } =
    [
        new(StatementCaption.NonCurrentAssets, [StatementLine.IntangibleAssets, StatementLine.TangibleAssets, StatementLine.Investments]),
        new(
            StatementCaption.CurrentAssets,
            [StatementLine.Inventories, StatementLine.Receivables, StatementLine.Securities, StatementLine.CashAndBank]),
    ];

    /// <summary>
    /// The equity: the items that an aktiebolag has under aktiebolagslagen (8 kap. 1 §), named as in the formula for a
    /// small enterprise (bilaga V), and the profits of earlier periods. The period's profit comes last, worked out from
    /// the income statement, so no account is put on it.
    /// </summary>
    public static BalanceSheetPart Equity { get; } = new(
        StatementCaption.Equity,
        [StatementLine.ShareCapital, StatementLine.SharePremiumFund, StatementLine.RevaluationFund, StatementLine.OtherFunds, StatementLine.RetainedEarnings]);

    /// <summary>The parts after the equity, with the short-term liabilities on their own (4 kap. 2 §).</summary>
    public static IReadOnlyList<BalanceSheetPart> Liabilities { get; } =
    [
        new(null, [StatementLine.AccumulatedAppropriations]),
        new(null, [StatementLine.Provisions]),
        new(StatementCaption.Liabilities, [StatementLine.LongTermLiabilities, StatementLine.ShortTermLiabilities]),
    ];

    private static readonly IReadOnlyList<StatementLine> IncomeStatementLines = [.. IncomeStatement.SelectMany(step => step.Lines)];
    private static readonly IReadOnlyList<StatementLine> AssetLines = [.. Assets.SelectMany(part => part.Lines)];
    private static readonly IReadOnlyList<StatementLine> LiabilityLines = [.. Liabilities.SelectMany(part => part.Lines)];

    /// <summary>
    /// The lines that an account of a type can be put on, in the order of the formulas: an income or a cost on a line of
    /// the income statement, and an asset, equity or a liability on a line of its own part of the balance sheet.
    /// </summary>
    public static IReadOnlyList<StatementLine> LinesFor(AccountType type) => type switch
    {
        AccountType.Asset => AssetLines,
        AccountType.Equity => Equity.Lines,
        AccountType.Liability => LiabilityLines,
        AccountType.Revenue or AccountType.Expense => IncomeStatementLines,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>Whether an account of a type can be put on a line.</summary>
    public static bool Fits(StatementLine line, AccountType type) => LinesFor(type).Contains(line);
}
