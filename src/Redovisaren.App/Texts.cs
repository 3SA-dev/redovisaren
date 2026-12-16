using System.Globalization;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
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
    public static string SavedNow(string text) => Format(text, DateTime.Now.ToString("H.mm", CultureInfo.InvariantCulture));

    /// <summary>A fiscal year as "1.1.2026–31.12.2026".</summary>
    public static string Period(FiscalYear year) => $"{DateText.Format(year.Start)}–{DateText.Format(year.End)}";

    /// <summary>All fiscal years in a file, oldest first.</summary>
    public static string Periods(IEnumerable<FiscalYear> years) => string.Join(", ", years.Select(Period));

    /// <summary>An account as the program shows it: "1910 Bankkonto".</summary>
    public static string Account(Account account) => $"{account.Number} {account.Name}";

    public static string TypeName(AccountType type) => type switch
    {
        AccountType.Asset => Strings.AccountTypeAsset,
        AccountType.Liability => Strings.AccountTypeLiability,
        AccountType.Equity => Strings.AccountTypeEquity,
        AccountType.Revenue => Strings.AccountTypeRevenue,
        AccountType.Expense => Strings.AccountTypeExpense,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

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
        FiscalYearErrorKind.EndsBeforeStart => Strings.FiscalYearEndsBeforeStart,
        FiscalYearErrorKind.TooLong => Format(Strings.FiscalYearTooLong, FiscalYear.MaxMonths),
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
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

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
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };
}
