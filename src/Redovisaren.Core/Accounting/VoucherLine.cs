using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Accounting;

/// <summary>
/// One line of a voucher. A positive amount is a debit, a negative amount a credit, so the lines
/// of a balanced voucher add up to zero.
/// </summary>
public sealed record VoucherLine
{
    public VoucherLine(string accountNumber, Money amount, VatTag? vat = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountNumber);
        AccountNumber = accountNumber;
        Amount = amount;
        Vat = vat;
    }

    public string AccountNumber { get; }

    public Money Amount { get; }

    public VatTag? Vat { get; }

    public Money Debit => Amount.IsPositive ? Amount : Money.Zero;

    public Money Credit => Amount.IsNegative ? Amount.Negate() : Money.Zero;
}
