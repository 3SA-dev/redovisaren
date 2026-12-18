namespace Redovisaren.Core.Accounting;

/// <summary>
/// Why a voucher cannot be booked, or why a voucher booked earlier breaks the rules. The user
/// interface turns these into Swedish text.
/// </summary>
public enum VoucherErrorKind
{
    MissingDescription,
    TooFewLines,
    ZeroAmountLine,
    Unbalanced,
    UnknownAccount,
    InactiveAccount,
    DateOutsideFiscalYear,
    FiscalYearLocked,
    CorrectedVoucherNotFound,
    VoucherAlreadyCorrected,

    /// <summary>Only in books read back: the voucher numbers do not run without gaps.</summary>
    NumberOutOfSequence,

    /// <summary>Only in books read back: a correction does not reverse every line of the voucher it corrects.</summary>
    CorrectionDoesNotReverse,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="LineIndex">The line concerned, counted from 0, when the error is about one line.</param>
/// <param name="AccountNumber">The account concerned, when the error is about an account.</param>
/// <param name="Difference">For <see cref="VoucherErrorKind.Unbalanced"/>: debit minus credit.</param>
public sealed record VoucherError(
    VoucherErrorKind Kind,
    int? LineIndex = null,
    string? AccountNumber = null,
    Money? Difference = null);

/// <summary>Why opening balances cannot be used. The user interface turns these into Swedish text.</summary>
public enum OpeningBalanceErrorKind
{
    /// <summary>The balances do not add up to zero (debit minus credit).</summary>
    Unbalanced,
    UnknownAccount,

    /// <summary>A new or changed balance on an account that is no longer in use.</summary>
    InactiveAccount,

    /// <summary>Only balance sheet accounts carry over from one year to the next.</summary>
    NotABalanceSheetAccount,
    FiscalYearLocked,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="AccountNumber">The account concerned, when the error is about an account.</param>
/// <param name="Difference">For <see cref="OpeningBalanceErrorKind.Unbalanced"/>: debit minus credit.</param>
public sealed record OpeningBalanceError(OpeningBalanceErrorKind Kind, string? AccountNumber = null, Money? Difference = null);
