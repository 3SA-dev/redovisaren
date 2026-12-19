namespace Redovisaren.Core.Vat;

/// <summary>The parts of the VAT return (momsdeklaration) in MinSkatt, in the order of the return.</summary>
public enum VatReturnSection
{
    /// <summary>Skatt på inhemsk försäljning enligt skattesatserna.</summary>
    DomesticSalesTax,

    /// <summary>Moms på inköp och import.</summary>
    PurchaseAndImportTax,

    /// <summary>Moms som ska dras av.</summary>
    DeductibleTax,

    /// <summary>Moms att betala eller moms som berättigar till återbäring.</summary>
    TaxToPay,

    /// <summary>Försäljningar, inköp och importer.</summary>
    SalesPurchasesAndImports,
}

/// <summary>
/// A field of the VAT return in MinSkatt. The number in each comment is the field's code in Skatteförvaltningen's
/// record description of the return, which names the field the same way.
/// </summary>
public enum VatReturnField
{
    /// <summary>301, tax on domestic sales at the general rate: 25,5 %, or 24 % before 1.9.2024.</summary>
    GeneralRateTax,

    /// <summary>302, tax on domestic sales at the reduced rate: 13,5 %, or 14 % before 2026.</summary>
    ReducedRateTax,

    /// <summary>303, tax on domestic sales at 10 %.</summary>
    LowestRateTax,

    /// <summary>305, Moms på varuinköp från andra EU-länder.</summary>
    EuGoodsPurchaseTax,

    /// <summary>306, Moms på inköp av tjänster från andra EU-länder.</summary>
    EuServicePurchaseTax,

    /// <summary>304, Moms på import av varor från områden utanför EU.</summary>
    ImportTax,

    /// <summary>318, Moms på inköp av byggtjänster och metallskrot.</summary>
    ConstructionPurchaseTax,

    /// <summary>307, Moms som ska dras av för skatteperioden.</summary>
    DeductibleTax,

    /// <summary>308, the tax to pay, or below zero the tax to get back.</summary>
    TaxToPay,

    /// <summary>309, Omsättning enligt 0-skattesats.</summary>
    ZeroRateSales,

    /// <summary>311, Varuförsäljningar till andra EU-länder.</summary>
    EuGoodsSales,

    /// <summary>312, Försäljningar av tjänster till andra EU-länder.</summary>
    EuServiceSales,

    /// <summary>313, Varuinköp från andra EU-länder.</summary>
    EuGoodsPurchases,

    /// <summary>314, Inköp av tjänster från andra EU-länder.</summary>
    EuServicePurchases,

    /// <summary>310, Import av varor från områden utanför EU.</summary>
    Imports,

    /// <summary>319, Försäljningar av byggtjänster och metallskrot.</summary>
    ConstructionSales,

    /// <summary>320, Inköp av byggtjänster och metallskrot.</summary>
    ConstructionPurchases,
}

/// <summary>How the program fills in a field of the VAT return.</summary>
public enum VatFieldSource
{
    /// <summary>From the VAT codes on the voucher lines.</summary>
    VatCodes,

    /// <summary>From the other fields, as MinSkatt does: the taxes minus the deductible tax.</summary>
    OtherFields,

    /// <summary>
    /// Left empty by a company established only on Åland, which declares services bought from other EU countries as
    /// services bought from outside the EU (docs/regler.md).
    /// </summary>
    NotForAland,

    /// <summary>
    /// Not filled in, since the program has no VAT code for such events. The report says so instead of showing zero
    /// (CLAUDE.md rule 14).
    /// </summary>
    NotSupported,
}

/// <summary>A field of the VAT return: where it is in the return, and how the program fills it in.</summary>
/// <param name="Field">The field.</param>
/// <param name="Section">The part of the return that the field is in.</param>
/// <param name="Source">How the program fills it in.</param>
/// <param name="RateKind">For the tax on domestic sales, the kind of rate that the field is for.</param>
public sealed record VatReturnFieldInfo(VatReturnField Field, VatReturnSection Section, VatFieldSource Source, VatRateKind? RateKind = null);

/// <summary>
/// The fields of the VAT return in the order of the return in MinSkatt. Sources: vero.fi, "Deklarera och betala moms"
/// (updated 1.1.2026), and Skatteförvaltningen's record description of the return, VSRALVKV version 1.10 of 27.2.2026,
/// both checked 18.12.2026. See docs/regler.md.
/// </summary>
public static class VatReturnLayout
{
    public static IReadOnlyList<VatReturnFieldInfo> Fields { get; } =
    [
        new(VatReturnField.GeneralRateTax, VatReturnSection.DomesticSalesTax, VatFieldSource.VatCodes, VatRateKind.General),
        new(VatReturnField.ReducedRateTax, VatReturnSection.DomesticSalesTax, VatFieldSource.VatCodes, VatRateKind.Reduced),
        new(VatReturnField.LowestRateTax, VatReturnSection.DomesticSalesTax, VatFieldSource.VatCodes, VatRateKind.Lowest),
        new(VatReturnField.EuGoodsPurchaseTax, VatReturnSection.PurchaseAndImportTax, VatFieldSource.NotSupported),
        new(VatReturnField.EuServicePurchaseTax, VatReturnSection.PurchaseAndImportTax, VatFieldSource.NotForAland),
        new(VatReturnField.ImportTax, VatReturnSection.PurchaseAndImportTax, VatFieldSource.NotSupported),
        new(VatReturnField.ConstructionPurchaseTax, VatReturnSection.PurchaseAndImportTax, VatFieldSource.NotSupported),
        new(VatReturnField.DeductibleTax, VatReturnSection.DeductibleTax, VatFieldSource.VatCodes),
        new(VatReturnField.TaxToPay, VatReturnSection.TaxToPay, VatFieldSource.OtherFields),
        new(VatReturnField.ZeroRateSales, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
        new(VatReturnField.EuGoodsSales, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
        new(VatReturnField.EuServiceSales, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
        new(VatReturnField.EuGoodsPurchases, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
        new(VatReturnField.EuServicePurchases, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotForAland),
        new(VatReturnField.Imports, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
        new(VatReturnField.ConstructionSales, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
        new(VatReturnField.ConstructionPurchases, VatReturnSection.SalesPurchasesAndImports, VatFieldSource.NotSupported),
    ];

    /// <summary>The field for the tax on domestic sales at a kind of rate.</summary>
    public static VatReturnField SalesTaxField(VatRateKind kind) => Fields.Single(f => f.RateKind == kind).Field;
}
