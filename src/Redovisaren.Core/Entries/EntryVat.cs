using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Entries;

/// <summary>Which VAT an entry can have.</summary>
public static class EntryVat
{
    /// <summary>
    /// The VAT codes and kinds of rate that an entry can have, in the order a receipt offers them: purchases first, since
    /// most receipts are costs. Only the cases that the company needs are supported (docs/plan.md, Momskoder, and CLAUDE.md
    /// rule 13): a service from abroad and a sale only at the general rate. The kind of rate means nothing without VAT.
    /// </summary>
    public static IReadOnlyList<(VatCode Code, VatRateKind Kind)> Supported { get; } =
    [
        (VatCode.DomesticPurchase, VatRateKind.General),
        (VatCode.DomesticPurchase, VatRateKind.Reduced),
        (VatCode.DomesticPurchase, VatRateKind.Lowest),
        (VatCode.ForeignServicePurchase, VatRateKind.General),
        (VatCode.None, VatRateKind.General),
        (VatCode.DomesticSale, VatRateKind.General),
    ];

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
