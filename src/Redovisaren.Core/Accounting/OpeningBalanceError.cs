namespace Redovisaren.Core.Accounting;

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
