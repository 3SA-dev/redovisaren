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

/// <summary>The sums of a debit and a credit column, each added up as typed.</summary>
/// <param name="Debit">The sum of the debit column.</param>
/// <param name="Credit">The sum of the credit column.</param>
/// <param name="AllRead">Whether every field is empty or an amount. The sums leave out the fields that are not.</param>
public sealed record DebitCreditTotals(Money Debit, Money Credit, bool AllRead)
{
    /// <summary>Debit minus credit: zero when the columns are equal.</summary>
    public Money Difference => Debit - Credit;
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

    /// <summary>
    /// Adds up amounts from the books in the two columns: the debits, which are the amounts above zero, and the
    /// credits, which are the amounts below zero, without their sign.
    /// </summary>
    public static (Money Debit, Money Credit) Sum(IEnumerable<Money> amounts)
    {
        ArgumentNullException.ThrowIfNull(amounts);
        var debit = Money.Zero;
        var credit = Money.Zero;
        foreach (var amount in amounts)
        {
            if (amount.IsPositive)
            {
                debit += amount;
            }
            else
            {
                credit -= amount;
            }
        }

        return (debit, credit);
    }

    /// <summary>
    /// Adds up the debit column and the credit column of some rows, each as typed: a minus sign counts,
    /// and a row may have an amount in both columns. The rules for one row are in <see cref="Read"/>.
    /// </summary>
    public static DebitCreditTotals Totals(IEnumerable<(string Debit, string Credit)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var debit = Money.Zero;
        var credit = Money.Zero;
        var allRead = true;
        foreach (var row in rows)
        {
            debit += AmountIn(row.Debit);
            credit += AmountIn(row.Credit);
        }

        return new DebitCreditTotals(debit, credit, allRead);

        // A field that is not an amount adds nothing to its sum.
        Money AmountIn(string column)
        {
            allRead &= TryReadColumn(column, out var amount);
            return amount;
        }
    }

    /// <summary>Reads one column on its own, where an empty column is zero.</summary>
    /// <returns>Whether the column is empty or holds an amount. When it does not, <paramref name="amount"/> is zero.</returns>
    private static bool TryReadColumn(string? text, out Money amount)
    {
        amount = Money.Zero;
        return string.IsNullOrWhiteSpace(text) || Money.TryParse(text, out amount);
    }
}
