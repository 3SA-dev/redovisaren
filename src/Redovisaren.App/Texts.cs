using System.Globalization;
using System.IO;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Reports;
using Redovisaren.Core.Vat;
using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>
/// Turns the values and errors of the bookkeeping core and the bookkeeping file into Swedish text.
/// The texts themselves are in Resources/Strings.resx.
/// </summary>
public static class Texts
{
    /// <summary>Fills in a text from Strings.resx that has places such as {0}.</summary>
    public static string Format(string text, params object?[] values) => string.Format(CultureInfo.CurrentCulture, text, values);

    /// <summary>
    /// Fills in the time now, as in "kl. 16.42", in a text that says that something was saved. The text
    /// stays in sight while the fields are changed again, so it says when the save was.
    /// </summary>
    /// <param name="text">The text, with the time as {0}.</param>
    /// <param name="values">The text's other values, {1} and on, such as the number of a booked voucher.</param>
    public static string SavedNow(string text, params object?[] values) => Format(text, [ClockTime(DateTime.Now), .. values]);

    /// <summary>A date and a time of day, as in "18.12.2026 kl. 16.45".</summary>
    public static string DateAndTime(DateTime time) => Format(Strings.DateAndTime, DateText.Format(DateOnly.FromDateTime(time)), ClockTime(time));

    /// <summary>An amount with the euro sign: "1 234,56 €".</summary>
    public static string Euros(Money amount) => Format(Strings.Euros, amount);

    /// <summary>The days from one date to another, as "1.1.2026–31.12.2026".</summary>
    public static string Period(DateOnly start, DateOnly end) => $"{DateText.Format(start)}–{DateText.Format(end)}";

    /// <summary>A fiscal year as "1.1.2026–31.12.2026".</summary>
    public static string Period(FiscalYear year) => Period(year.Start, year.End);

    /// <summary>All fiscal years in a file, oldest first.</summary>
    public static string Periods(IEnumerable<FiscalYear> years) => string.Join(", ", years.Select(Period));

    /// <summary>An account as the program shows it: "1910 Bankkonto".</summary>
    public static string Account(Account account) => $"{account.Number} {account.Name}";

    /// <summary>An account in the books, with its name from the chart: "1910 Bankkonto".</summary>
    /// <remarks>An account in the books is always in the chart, since an account that is used cannot be removed.</remarks>
    public static string Account(ChartOfAccounts chart, string number) =>
        chart.TryGet(number, out var account) ? Account(account) : number;

    public static string TypeName(AccountType type) => type switch
    {
        AccountType.Asset => Strings.AccountTypeAsset,
        AccountType.Liability => Strings.AccountTypeLiability,
        AccountType.Equity => Strings.AccountTypeEquity,
        AccountType.Revenue => Strings.AccountTypeRevenue,
        AccountType.Expense => Strings.AccountTypeExpense,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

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
    public static string? StatementUnassigned(IEnumerable<string> numbers)
    {
        var list = numbers.ToList();
        return list.Count > 0 ? Format(Strings.StatementUnassignedNote, string.Join(", ", list)) : null;
    }

    /// <param name="kind">What is wrong.</param>
    /// <param name="number">The account number as typed.</param>
    public static string AccountError(AccountErrorKind kind, string number) => kind switch
    {
        AccountErrorKind.MissingNumber => Strings.AccountMissingNumber,
        AccountErrorKind.NumberNotDigits => Strings.AccountNumberNotDigits,
        AccountErrorKind.NumberInUse => Format(Strings.AccountNumberInUse, number),
        AccountErrorKind.MissingName => Strings.AccountMissingName,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string FiscalYearError(FiscalYearErrorKind kind) => kind switch
    {
        FiscalYearErrorKind.EndsBeforeStart => Strings.PeriodEndsBeforeStart,
        FiscalYearErrorKind.TooLong => Format(Strings.FiscalYearTooLong, FiscalYear.MaxMonths),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <param name="kind">What is wrong.</param>
    /// <param name="year">The fiscal year whose books the reports show.</param>
    public static string ReportPeriodError(ReportPeriodErrorKind kind, FiscalYear year) => kind switch
    {
        ReportPeriodErrorKind.EndsBeforeStart => Strings.PeriodEndsBeforeStart,
        ReportPeriodErrorKind.OutsideFiscalYear => Format(Strings.ReportPeriodOutsideFiscalYear, Period(year)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string SettingsError(SettingsError error) => error.Kind switch
    {
        SettingsErrorKind.MissingCompanyName => Strings.SettingsMissingCompanyName,
        SettingsErrorKind.UnknownAccount => Format(Strings.SettingsUnknownAccount, error.AccountNumber),
        SettingsErrorKind.InactiveAccount => Format(Strings.SettingsInactiveAccount, error.AccountNumber),
        SettingsErrorKind.NoPaymentMethods => Strings.SettingsNoPaymentMethods,
        SettingsErrorKind.MissingPaymentMethodName => Strings.SettingsMissingPaymentMethodName,
        SettingsErrorKind.DuplicatePaymentMethodName => Strings.SettingsDuplicatePaymentMethodName,
        SettingsErrorKind.MissingTemplateName => Strings.SettingsMissingTemplateName,
        SettingsErrorKind.DuplicateTemplateName => Strings.SettingsDuplicateTemplateName,
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>
    /// What a template fills in besides its name, as in "6800 IT-tjänster · Ingen moms · Betalt privat · 20,00 €". The
    /// payment method is named by the account it went through when none goes through that account any longer.
    /// </summary>
    public static string TemplateSummary(EntryTemplate template, ChartOfAccounts chart, CompanySettings settings) => Format(
        Strings.TemplateSummary,
        Account(chart, template.AccountNumber),
        VatChoice(template.VatCode, template.RateKind, percent: null),
        settings.PaymentMethodOf(template)?.Name ?? Account(chart, template.CounterAccountNumber),
        template.Amount is { } amount ? Euros(amount) : Strings.TemplateWithoutAmount);

    /// <summary>A sentence that says whether the debit and the credit column add up to the same, or how much they differ.</summary>
    public static string Difference(DebitCreditTotals totals) =>
        !totals.AllRead ? Strings.DifferenceUnknown
        : totals.Difference.IsZero ? Strings.DebitEqualsCredit
        : totals.Difference.IsPositive ? Format(Strings.DebitExceedsCredit, totals.Difference)
        : Format(Strings.CreditExceedsDebit, totals.Difference.Negate());

    /// <summary>Why the debit and the credit of a row cannot be read, said next to the row.</summary>
    public static string DebitCreditError(DebitCreditErrorKind kind) => kind switch
    {
        DebitCreditErrorKind.NotAnAmount => Strings.AmountNotAnAmount,
        DebitCreditErrorKind.Negative => Strings.AmountNegative,
        DebitCreditErrorKind.BothSides => Strings.AmountOnBothSides,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// Why opening balances were not saved. An error about an account is said next to the account's row,
    /// the others next to the save button.
    /// </summary>
    public static string OpeningBalanceError(OpeningBalanceErrorKind kind) => kind switch
    {
        OpeningBalanceErrorKind.Unbalanced => Strings.OpeningBalancesUnbalanced,
        OpeningBalanceErrorKind.UnknownAccount => Strings.OpeningBalanceUnknownAccount,
        OpeningBalanceErrorKind.InactiveAccount => Strings.OpeningBalanceInactiveAccount,
        OpeningBalanceErrorKind.NotABalanceSheetAccount => Strings.OpeningBalanceNotABalanceSheetAccount,
        OpeningBalanceErrorKind.FiscalYearLocked => Strings.OpeningBalancesLocked,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// A VAT code with its rate, as a receipt offers it: "Inhemskt köp, 25,5 %".
    /// </summary>
    /// <param name="percent">The rate on the receipt's date, or null when it is not known; then the kind of rate is named.</param>
    public static string VatChoice(VatCode code, VatRateKind kind, decimal? percent)
    {
        var rate = percent is { } known ? Percent(known) : RateKindName(kind);
        return code switch
        {
            VatCode.None => Strings.VatNone,
            VatCode.DomesticPurchase => Format(Strings.VatDomesticPurchase, rate),
            VatCode.DomesticSale => Format(Strings.VatDomesticSale, rate),
            VatCode.ForeignServicePurchase => Format(Strings.VatForeignServicePurchase, rate),
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
    }

    /// <summary>A part of the VAT return, as MinSkatt names it.</summary>
    public static string VatSection(VatReturnSection section) => section switch
    {
        VatReturnSection.DomesticSalesTax => Strings.VatSectionDomesticSalesTax,
        VatReturnSection.PurchaseAndImportTax => Strings.VatSectionPurchaseAndImportTax,
        VatReturnSection.DeductibleTax => Strings.VatSectionDeductibleTax,
        VatReturnSection.TaxToPay => Strings.VatSectionTaxToPay,
        VatReturnSection.SalesPurchasesAndImports => Strings.VatSectionSalesPurchasesAndImports,
        _ => throw new ArgumentOutOfRangeException(nameof(section)),
    };

    /// <summary>
    /// A field of the VAT return, as MinSkatt names it. The tax on domestic sales is named by its rates on the days of
    /// the report, as in "25,5 %", and the tax to pay by whether it is to pay or to get back.
    /// </summary>
    public static string VatField(VatReportField field, ReportPeriod period)
    {
        if (field.Info.RateKind is { } kind)
        {
            var percents = VatRateTable.Finland.PercentsBetween(kind, period.Start, period.End);
            return percents.Count > 0 ? string.Join(Strings.VatRatesJoin, percents.Select(Percent)) : RateKindName(kind);
        }

        return field.Info.Field switch
        {
            VatReturnField.EuGoodsPurchaseTax => Strings.VatFieldEuGoodsPurchaseTax,
            VatReturnField.EuServicePurchaseTax => Strings.VatFieldEuServicePurchaseTax,
            VatReturnField.ImportTax => Strings.VatFieldImportTax,
            VatReturnField.ConstructionPurchaseTax => Strings.VatFieldConstructionPurchaseTax,
            VatReturnField.DeductibleTax => Strings.VatFieldDeductibleTax,
            VatReturnField.TaxToPay => field.Amount?.IsNegative == true ? Strings.VatFieldTaxToGetBack : Strings.VatFieldTaxToPay,
            VatReturnField.ZeroRateSales => Strings.VatFieldZeroRateSales,
            VatReturnField.EuGoodsSales => Strings.VatFieldEuGoodsSales,
            VatReturnField.EuServiceSales => Strings.VatFieldEuServiceSales,
            VatReturnField.EuGoodsPurchases => Strings.VatFieldEuGoodsPurchases,
            VatReturnField.EuServicePurchases => Strings.VatFieldEuServicePurchases,
            VatReturnField.Imports => Strings.VatFieldImports,
            VatReturnField.ConstructionSales => Strings.VatFieldConstructionSales,
            VatReturnField.ConstructionPurchases => Strings.VatFieldConstructionPurchases,
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
    }

    /// <summary>What a field of the VAT report holds, or why the program does not fill it in.</summary>
    public static string VatFieldExplanation(VatReportField field) => field.Info.Source switch
    {
        VatFieldSource.VatCodes when field.Entries.Count == 0 => string.Join(' ', VatCodesIn(field.Info), Strings.VatNoEntries),
        VatFieldSource.VatCodes => VatCodesIn(field.Info),
        VatFieldSource.OtherFields => Strings.VatTaxToPayExplanation,
        VatFieldSource.NotForAland => Strings.VatNotForAlandExplanation,
        VatFieldSource.NotSupported => Strings.VatNotSupportedExplanation,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Whether a VAT account agrees with the VAT codes, and if not, why.</summary>
    public static string VatAccountCheck(VatAccountCheck check)
    {
        if (check.Agrees)
        {
            return Strings.VatAccountAgrees;
        }

        string?[] sentences =
        [
            check.Difference.IsZero
                ? Format(Strings.VatAccountChangedAsVatCodes, Euros(check.OnAccount))
                : Format(Strings.VatAccountDiffers, Euros(check.OnAccount), Euros(check.ByVatCodes), Euros(check.Difference)),
            VoucherSentence(Strings.VatAccountCorrectedVouchers, check.PairedInThePeriod.Select(entry => entry.Voucher.Number)),
            VoucherSentence(Strings.VatAccountPairedOutsideThePeriod, check.PairedOutsideThePeriod.Select(entry => entry.Voucher.Number)),
            check.LeftToCheck.Count > 0 ? Strings.VatAccountDifferenceAdvice : null,
        ];
        return string.Join(' ', sentences.OfType<string>());
    }

    /// <summary>Which vouchers have VAT that the VAT report cannot put in any field, or null when there are none.</summary>
    public static string? VatUnplaced(IReadOnlyList<Voucher> vouchers) =>
        VoucherSentence(Strings.VatUnplacedNote, vouchers.Select(voucher => voucher.Number));

    /// <summary>A VAT rate: "25,5 %".</summary>
    private static string Percent(decimal percent) => Format(Strings.Percent, NumberText.Format(percent, "0.##"));

    /// <summary>Which VAT a field that the VAT codes fill in holds.</summary>
    private static string VatCodesIn(VatReturnFieldInfo field) => field switch
    {
        { RateKind: not null } => Strings.VatSalesTaxExplanation,
        { Field: VatReturnField.DeductibleTax } => Strings.VatDeductibleTaxExplanation,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    private static string RateKindName(VatRateKind kind) => kind switch
    {
        VatRateKind.General => Strings.VatRateGeneral,
        VatRateKind.Reduced => Strings.VatRateReduced,
        VatRateKind.Lowest => Strings.VatRateLowest,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Why the fields of a receipt give no voucher lines, said where the lines would be.</summary>
    /// <remarks>The form has no field for a VAT amount, so the errors about one never come from it.</remarks>
    public static string EntryError(EntryErrorKind kind) => kind switch
    {
        EntryErrorKind.ZeroAmount => Strings.ReceiptZeroAmount,
        EntryErrorKind.VatCodeDoesNotMatchDirection => Strings.VatCodeDoesNotMatchAccount,
        EntryErrorKind.NoVatRateForDate => Strings.NoVatRateForDate,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Why a voucher or a correction was not booked, said next to the field it is about or next to the button.</summary>
    /// <param name="error">What is wrong.</param>
    /// <param name="year">The fiscal year the voucher was booked in.</param>
    public static string VoucherError(VoucherError error, FiscalYear year) => error.Kind switch
    {
        VoucherErrorKind.MissingDescription => Strings.VoucherMissingDescription,
        VoucherErrorKind.TooFewLines => Strings.VoucherTooFewLines,
        VoucherErrorKind.ZeroAmountLine => Strings.VoucherZeroAmountLine,
        VoucherErrorKind.Unbalanced => Strings.VoucherUnbalanced,
        VoucherErrorKind.UnknownAccount => Format(Strings.VoucherUnknownAccount, error.AccountNumber),
        VoucherErrorKind.InactiveAccount => Format(Strings.VoucherInactiveAccount, error.AccountNumber),
        VoucherErrorKind.DateOutsideFiscalYear => Format(Strings.VoucherDateOutsideFiscalYear, Period(year)),
        VoucherErrorKind.FiscalYearLocked => Strings.VoucherFiscalYearLocked,
        VoucherErrorKind.CorrectedVoucherNotFound => Strings.CorrectedVoucherNotFound,
        VoucherErrorKind.VoucherAlreadyCorrected => Strings.VoucherAlreadyCorrected,
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>
    /// What a form says next to its button when a voucher was not booked: the first error that has no field of its
    /// own, or else that the errors are shown next to the fields.
    /// </summary>
    /// <param name="others">The errors that are not shown next to a field.</param>
    /// <param name="year">The fiscal year the voucher was booked in.</param>
    public static string VoucherNotBooked(IReadOnlyList<VoucherError> others, FiscalYear year) =>
        others.Count > 0 ? VoucherError(others[0], year) : Strings.VoucherNotBooked;

    /// <summary>Why a file could not be attached, or why a document could not be shown.</summary>
    public static string DocumentFileError(DocumentFileErrorKind kind) => kind switch
    {
        DocumentFileErrorKind.UnsupportedType => Strings.DocumentUnsupportedType,
        DocumentFileErrorKind.TooLarge => Format(Strings.DocumentTooLarge, DocumentFiles.MaxMegabytes),
        DocumentFileErrorKind.Empty => Strings.DocumentEmpty,
        DocumentFileErrorKind.CannotRead => Strings.DocumentCannotRead,
        DocumentFileErrorKind.CannotWrite => Strings.DocumentCannotWrite,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// Which other vouchers of the fiscal year a document belongs to, as in "Hör också till verifikat 3, 7.", or null
    /// when it belongs to no other.
    /// </summary>
    /// <param name="vouchers">The vouchers the document belongs to.</param>
    /// <param name="year">The fiscal year on the page.</param>
    /// <param name="except">The voucher on the page, which is not mentioned.</param>
    public static string? AlsoBelongsTo(IEnumerable<VoucherReference> vouchers, FiscalYear year, int? except = null) =>
        VoucherSentence(Strings.DocumentAlsoBelongsTo, NumbersIn(vouchers, year).Where(number => number != except));

    /// <summary>
    /// Why a file was not added to the inbox although the bookkeeping file has exactly the same document: it waits in the
    /// inbox already, or it belongs to a voucher, as in "Filen är redan underlag till verifikat 3.".
    /// </summary>
    /// <param name="document">The document that the bookkeeping file has, maybe under another name.</param>
    /// <param name="year">The fiscal year that vouchers are booked in.</param>
    public static string AlreadyStored(AttachmentInfo document, FiscalYear year) =>
        document.IsInInbox
            ? Strings.InboxAlreadyThere
            : VoucherSentence(Strings.InboxAlreadyBooked, NumbersIn(document.Vouchers, year)) ?? Strings.InboxBookedInAnotherYear;

    /// <summary>A sentence about a file with the file's name in front, as in "kvitto.pdf: Filen är tom.".</summary>
    public static string WithFileName(string path, string sentence) => Format(Strings.WithFileName, Path.GetFileName(path), sentence);

    /// <summary>Sentences on lines of their own, such as why each of several files was not taken, or null when there are none.</summary>
    public static string? Lines(IReadOnlyCollection<string> sentences) => sentences.Count == 0 ? null : string.Join(Environment.NewLine, sentences);

    /// <summary>A sentence that names vouchers by their numbers, as in "3, 7", or null when there are none.</summary>
    /// <param name="format">The sentence, with {0} where the numbers go.</param>
    /// <param name="numbers">The numbers of the vouchers.</param>
    private static string? VoucherSentence(string format, IEnumerable<int> numbers)
    {
        var list = numbers.ToList();
        return list.Count > 0 ? Format(format, string.Join(", ", list)) : null;
    }

    /// <summary>The numbers of those of the vouchers that are booked in a fiscal year.</summary>
    private static IEnumerable<int> NumbersIn(IEnumerable<VoucherReference> vouchers, FiscalYear year) =>
        vouchers.Where(voucher => voucher.FiscalYearStart == year.Start).Select(voucher => voucher.Number);

    /// <summary>Why no backup could be made, as a sentence that says what to do.</summary>
    /// <param name="error">What went wrong.</param>
    /// <param name="folder">The backup folder.</param>
    public static string BackupError(BackupException error, string folder) => error.Kind switch
    {
        BackupErrorKind.FolderNotFound => Format(Strings.BackupFolderNotFound, folder),
        BackupErrorKind.NoAccess => Format(Strings.BackupNoAccess, folder),
        BackupErrorKind.CopyNotWhole => Strings.BackupCopyNotWhole,
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>Why a bookkeeping file could not be opened or created, as a sentence about the file.</summary>
    public static string FileError(BookkeepingFileException error) => error.Kind switch
    {
        BookkeepingFileErrorKind.NotFound => Strings.FileNotFound,
        BookkeepingFileErrorKind.AlreadyExists => Strings.FileAlreadyExists,
        BookkeepingFileErrorKind.NotABookkeepingFile => Strings.FileNotABookkeepingFile,
        BookkeepingFileErrorKind.NewerVersion => Strings.FileNewerVersion,
        BookkeepingFileErrorKind.InUse => Strings.FileInUse,
        BookkeepingFileErrorKind.NoAccess => Strings.FileNoAccess,
        BookkeepingFileErrorKind.InvalidBooks => error.BrokenRule?.VoucherNumber is { } number
            ? Format(Strings.FileInvalidVoucher, number)
            : Strings.FileInvalidOpeningBalances,
        BookkeepingFileErrorKind.BackupCopy => Strings.FileIsBackupCopy,
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>A time of day as the program writes it, as in "16.45".</summary>
    private static string ClockTime(DateTime time) => time.ToString("H.mm", CultureInfo.InvariantCulture);
}
