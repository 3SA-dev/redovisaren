namespace Redovisaren.Core.Accounting;

/// <summary>
/// Why a debit and a credit column cannot be read as one amount. The user interface turns these
/// into Swedish text.
/// </summary>
public enum DebitCreditErrorKind
{
    /// <summary>A column holds something that is not an amount with at most two decimals.</summary>
    NotAnAmount,

    /// <summary>A column holds an amount below zero, which belongs in the other column without its sign.</summary>
    Negative,

    /// <summary>Both columns hold an amount, so it is unclear which side the amount is on.</summary>
    BothSides,
}

/// <summary>
/// An amount as people write it in a bokslut: in one of two columns, debit or credit. The books
/// store it with a sign instead, a debit as a positive amount and a credit as a negative one (see
/// <see cref="VoucherLine"/>), and this is the one place that turns the columns into the sign and back.
/// </summary>
public static class DebitCredit
{
    /// <summary>
    /// Reads a debit and a credit column as one amount: the debit as a positive amount, the credit as
    /// a negative one. A column that is empty or zero has nothing on its side, so two such columns
    /// read as zero.
    /// </summary>
    /// <returns>What is wrong, or null when <paramref name="amount"/> holds the amount.</returns>
    public static DebitCreditErrorKind? Read(string? debit, string? credit, out Money amount)
    {
        amount = Money.Zero;
        if (!TryReadColumn(debit, out var debitAmount) || !TryReadColumn(credit, out var creditAmount))
        {
            return DebitCreditErrorKind.NotAnAmount;
        }

        if (debitAmount.IsNegative || creditAmount.IsNegative)
        {
            return DebitCreditErrorKind.Negative;
        }

        if (!debitAmount.IsZero && !creditAmount.IsZero)
        {
            return DebitCreditErrorKind.BothSides;
        }

        amount = debitAmount - creditAmount;
        return null;
    }

    /// <summary>
    /// Writes an amount in the two columns: a positive amount in the debit column, a negative one
    /// without its sign in the credit column, and zero as two empty columns.
    /// </summary>
    public static (string Debit, string Credit) Write(Money amount) =>
        (amount.IsPositive ? amount.ToString() : "", amount.IsNegative ? amount.Negate().ToString() : "");

    /// <summary>Reads one column on its own, where an empty column is zero.</summary>
    /// <returns>Whether the column is empty or holds an amount.</returns>
    public static bool TryReadColumn(string? text, out Money amount)
    {
        amount = Money.Zero;
        return string.IsNullOrWhiteSpace(text) || Money.TryParse(text, out amount);
    }
}
