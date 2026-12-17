using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A row with a debit and a credit field as the owner types them, and an error shown under the row. The opening
/// balances and the Fri tab of a voucher are made of such rows.
/// </summary>
public abstract class DebitCreditRow : ObservableObject
{
    public string Debit
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string Credit
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? Error
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Reads the row's amount, a debit above zero and a credit below, or says under the row why it cannot be read.</summary>
    /// <returns>Whether the amount could be read. A row without amounts is read as zero.</returns>
    public bool TryReadAmount(out Money amount)
    {
        var error = DebitCredit.Read(Debit, Credit, out amount);
        Error = error is { } kind ? Texts.DebitCreditError(kind) : null;
        return error is null;
    }
}

/// <summary>The sums of the debit and the credit column while the owner types, and a sentence about how much they differ.</summary>
/// <param name="quietUntilTyped">
/// Whether the sentence waits until an amount is typed, for a form that starts empty and so has nothing to compare.
/// </param>
public sealed class DebitCreditSums(bool quietUntilTyped) : ObservableObject
{
    /// <summary>The sums as amounts, and whether every typed amount could be read.</summary>
    public DebitCreditTotals Totals { get; private set; } = new(Money.Zero, Money.Zero, AllRead: true);

    /// <summary>The sum of the debit column as typed, without the fields that are not amounts.</summary>
    public string DebitTotal
    {
        get;
        private set => SetProperty(ref field, value);
    } = "";

    /// <summary>The sum of the credit column as typed, without the fields that are not amounts.</summary>
    public string CreditTotal
    {
        get;
        private set => SetProperty(ref field, value);
    } = "";

    /// <summary>A sentence that says whether debit and credit are equal, or how much they differ.</summary>
    public string? Difference
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Adds up the columns again, after a row is typed in, added or removed.</summary>
    public void Update(IReadOnlyCollection<DebitCreditRow> rows)
    {
        Totals = DebitCredit.Totals(rows.Select(row => (row.Debit, row.Credit)));
        DebitTotal = Totals.Debit.ToString();
        CreditTotal = Totals.Credit.ToString();
        var nothingTyped = rows.All(row => string.IsNullOrWhiteSpace(row.Debit) && string.IsNullOrWhiteSpace(row.Credit));
        Difference = quietUntilTyped && nothingTyped ? null : Texts.Difference(Totals);
    }
}
