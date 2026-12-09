namespace Redovisaren.Core.Accounting;

/// <summary>
/// Books booked earlier, for example read from disk, break a bookkeeping rule: numbers with gaps,
/// a voucher that does not balance, and so on. Books like that must not be used silently.
/// </summary>
public sealed class InvalidBooksException : Exception
{
    internal InvalidBooksException(int voucherNumber, VoucherError error)
        : base($"Voucher {voucherNumber} breaks a bookkeeping rule: {error.Kind}.")
    {
        VoucherNumber = voucherNumber;
        VoucherError = error;
    }

    internal InvalidBooksException(OpeningBalanceError error)
        : base($"The opening balances break a bookkeeping rule: {error.Kind}.")
    {
        OpeningBalanceError = error;
    }

    /// <summary>The voucher that breaks a rule, or null when the opening balances do.</summary>
    public int? VoucherNumber { get; }

    /// <summary>The first rule the voucher breaks.</summary>
    public VoucherError? VoucherError { get; }

    /// <summary>The first rule the opening balances break.</summary>
    public OpeningBalanceError? OpeningBalanceError { get; }
}
