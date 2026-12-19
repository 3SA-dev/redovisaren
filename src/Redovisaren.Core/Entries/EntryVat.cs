using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Entries;

/// <summary>Which VAT an entry can have.</summary>
public static class EntryVat
{
    /// <summary>
    /// Whether an entry on an account of a type can have a VAT code: VAT on purchases where money goes out, VAT on sales
    /// where it comes in (see <see cref="EntryDirections.For"/>), and no VAT on any account.
    /// </summary>
    public static bool Fits(VatCode code, AccountType type) => code switch
    {
        VatCode.None => true,
        VatCode.DomesticPurchase or VatCode.ForeignServicePurchase => EntryDirections.For(type) == EntryDirection.Expense,
        VatCode.DomesticSale => EntryDirections.For(type) == EntryDirection.Income,
        _ => false,
    };
}
