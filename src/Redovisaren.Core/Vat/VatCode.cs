namespace Redovisaren.Core.Vat;

/// <summary>
/// How VAT applies to an entry. Only the cases the company needs are supported (CLAUDE.md rule 13).
/// </summary>
/// <remarks>
/// The company is established only on Åland. For such a company, services bought from sellers in
/// other EU countries are declared the same way as services bought from outside the EU, so one code,
/// <see cref="ForeignServicePurchase"/>, covers both (vero.fi guidance 48654, sections 4.2 and 4.4,
/// and 48679; see docs/regler.md). Goods bought from abroad, and sales outside Finland, are not
/// supported yet.
/// </remarks>
public enum VatCode
{
    /// <summary>No VAT, for example bank fees or rent of a room in a home.</summary>
    None,

    /// <summary>Purchase in Finland with VAT on the receipt, which the company deducts.</summary>
    DomesticPurchase,

    /// <summary>Sale in Finland with VAT that the company pays.</summary>
    DomesticSale,

    /// <summary>
    /// Service bought from a seller established outside Finland with no Finnish VAT on the invoice.
    /// The company computes the VAT itself (omvänd skattskyldighet), pays it and deducts it in the
    /// same period.
    /// </summary>
    ForeignServicePurchase,
}

/// <summary>What a voucher line holds, as far as the VAT return is concerned.</summary>
public enum VatLineRole
{
    /// <summary>The amount the VAT was computed on.</summary>
    Base,

    /// <summary>VAT the company deducts (ingående moms).</summary>
    InputVat,

    /// <summary>VAT the company owes (utgående moms), including VAT on foreign services.</summary>
    OutputVat,
}

/// <summary>
/// The VAT facts of a voucher line. The percentage is stored on the line, so that a booked
/// voucher keeps the rate it was computed with.
/// </summary>
public sealed record VatTag(VatCode Code, decimal Percent, VatLineRole Role);
