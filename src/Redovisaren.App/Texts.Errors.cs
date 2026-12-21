using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App;

// Why something was refused or went wrong, as sentences that the forms show.
public static partial class Texts
{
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

    /// <summary>Why the company settings cannot be used, said next to the part of the form that the error is about.</summary>
    public static string SettingsError(SettingsError error) => (error.Kind, error.Part) switch
    {
        (SettingsErrorKind.MissingName, SettingsPart.Company) => Strings.SettingsMissingCompanyName,
        (SettingsErrorKind.MissingName, SettingsPart.PaymentMethods) => Strings.SettingsMissingPaymentMethodName,
        (SettingsErrorKind.MissingName, SettingsPart.Templates) => Strings.SettingsMissingTemplateName,
        (SettingsErrorKind.DuplicateName, SettingsPart.PaymentMethods) => Strings.SettingsDuplicatePaymentMethodName,
        (SettingsErrorKind.DuplicateName, SettingsPart.Templates) => Strings.SettingsDuplicateTemplateName,
        (SettingsErrorKind.UnknownAccount, _) => Format(Strings.UnknownAccountNumber, error.AccountNumber),
        (SettingsErrorKind.InactiveAccount, _) => Format(Strings.SettingsInactiveAccount, error.AccountNumber),
        (SettingsErrorKind.NoPaymentMethods, _) => Strings.SettingsNoPaymentMethods,
        (SettingsErrorKind.VatCodeDoesNotFitAccount, _) => Strings.VatCodeDoesNotFitAccount,
        (SettingsErrorKind.InvalidBusinessId, _) => Strings.SettingsInvalidBusinessId,
        (SettingsErrorKind.MissingAddress, _) => Strings.SettingsMissingAddress,
        (SettingsErrorKind.InvalidIban, _) => Strings.SettingsInvalidIban,
        (SettingsErrorKind.InvalidBic, _) => Strings.SettingsInvalidBic,
        (SettingsErrorKind.InvalidPaymentTerm, _) => Format(Strings.SettingsInvalidPaymentTerm, InvoiceSettings.MaxPaymentTermDays),
        (SettingsErrorKind.InvalidFirstNumber, _) => Format(Strings.SettingsInvalidFirstNumber, NumberText.Format(InvoiceSettings.MaxFirstNumber, "N0")),
        (SettingsErrorKind.NotARevenueAccount, _) => Format(Strings.SettingsNotARevenueAccount, error.AccountNumber),
        (SettingsErrorKind.NotAnAssetAccount, _) => Format(Strings.SettingsNotAnAssetAccount, error.AccountNumber),
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>
    /// The first of the errors that are about a part of a form, such as a row, as <see cref="SettingsError"/> says it,
    /// or null when there is none. A part shows one error at a time.
    /// </summary>
    public static string? FirstSettingsError(IEnumerable<SettingsError> errors, Func<SettingsError, bool> isAbout) =>
        errors.Where(isAbout).Select(SettingsError).FirstOrDefault();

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
        OpeningBalanceErrorKind.UnknownAccount => Strings.UnknownAccount,
        OpeningBalanceErrorKind.InactiveAccount => Strings.OpeningBalanceInactiveAccount,
        OpeningBalanceErrorKind.NotABalanceSheetAccount => Strings.OpeningBalanceNotABalanceSheetAccount,
        OpeningBalanceErrorKind.FiscalYearLocked => Strings.OpeningBalancesLocked,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Why the fields of a receipt give no voucher lines, said where the lines would be.</summary>
    public static string EntryError(EntryErrorKind kind) => kind switch
    {
        EntryErrorKind.ZeroAmount => Strings.ReceiptZeroAmount,
        EntryErrorKind.UnknownAccount => Strings.UnknownAccount,
        EntryErrorKind.VatCodeDoesNotFitAccount => Strings.VatCodeDoesNotFitAccount,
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
        VoucherErrorKind.UnknownAccount => Format(Strings.UnknownAccountNumber, error.AccountNumber),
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
}
