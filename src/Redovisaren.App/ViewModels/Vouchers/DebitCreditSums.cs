using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>The sums of the debit and the credit column while the owner types, and a sentence about how much they differ.</summary>
/// <param name="quietUntilTyped">
/// Whether the sentence waits until an amount is typed, for a form that starts empty and so has nothing to compare.
/// </param>
public sealed class DebitCreditSums(bool quietUntilTyped) : ObservableObject
{
    /// <summary>The sums as amounts, and whether every typed amount could be read.</summary>
    public DebitCreditTotals Totals
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(DebitTotal));
                OnPropertyChanged(nameof(CreditTotal));
            }
        }
    } = new(Money.Zero, Money.Zero, AllRead: true);

    /// <summary>
    /// The sum of the debit column as typed, or nothing while a field is not an amount: a sum without that field would
    /// look right and be wrong.
    /// </summary>
    public string DebitTotal => Totals.AllRead ? Totals.Debit.ToString() : "";

    /// <summary>The sum of the credit column as typed, or nothing while a field is not an amount.</summary>
    public string CreditTotal => Totals.AllRead ? Totals.Credit.ToString() : "";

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
        Difference = quietUntilTyped && rows.All(row => row.HasNoAmount) ? null : Texts.Difference(Totals);
    }
}
