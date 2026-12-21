using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Invoicing;

/// <summary>
/// What the rows of an invoice come to: the total with VAT, the VAT in it and the tax base. The invoice sells services
/// at the general VAT rate of the day they were done (docs/regler.md, Fakturor). The prices are with VAT, so the VAT is
/// computed on the total and rounded once, as the Tax Administration's guidance on invoices says. The form for a new
/// invoice shows the sums while the rows are typed, before the invoice is checked.
/// </summary>
public sealed record InvoiceSums
{
    /// <summary>The kind of VAT rate that an invoice sells at: the general rate, since the company sells services.</summary>
    public const VatRateKind RateKind = VatRateKind.General;

    private InvoiceSums(decimal vatPercent, Money total)
    {
        VatPercent = vatPercent;
        Total = total;
        Vat = VatAmounts.IncludedIn(total, vatPercent);
    }

    /// <summary>The general VAT rate on the delivery date.</summary>
    public decimal VatPercent { get; }

    /// <summary>What the customer pays: the sum of the rows, with VAT.</summary>
    public Money Total { get; }

    /// <summary>The VAT included in the total.</summary>
    public Money Vat { get; }

    /// <summary>The total without VAT: the tax base (skattegrund).</summary>
    public Money TaxBase => Total - Vat;

    /// <summary>
    /// The sums of rows of services done on a day, or null when a row is too large for an amount (see
    /// <see cref="InvoiceRow.Amount"/>) or the rates have no rate for the day.
    /// </summary>
    /// <param name="deliveryDate">The day the services were done, which decides the VAT rate.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="rates">The VAT rates.</param>
    public static InvoiceSums? On(DateOnly deliveryDate, IEnumerable<InvoiceRow> rows, VatRateTable rates)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(rates);
        var amounts = rows.Select(row => row.Amount).ToList();
        return !amounts.Contains(null) && rates.TryGetPercent(RateKind, deliveryDate, out var percent)
            ? new InvoiceSums(percent, Money.Sum(amounts.OfType<Money>()))
            : null;
    }

    /// <summary>
    /// The price of one of a row without VAT, which an invoice must show. It is computed from the price with VAT and
    /// rounded to cents only to be shown: the sums come from the prices with VAT.
    /// </summary>
    public Money UnitPriceWithoutVat(InvoiceRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.UnitPrice - VatAmounts.IncludedIn(row.UnitPrice, VatPercent);
    }
}
