using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Invoicing;

/// <summary>One row of an invoice: what was sold, how many, and the price of one with VAT, as the owner types them.</summary>
/// <param name="Description">What was sold, such as a service.</param>
/// <param name="Quantity">How many, such as hours, with at most two decimals.</param>
/// <param name="UnitPrice">The price of one, with VAT.</param>
public sealed record InvoiceRow(string Description, decimal Quantity, Money UnitPrice)
{
    /// <summary>The row's amount with VAT: the quantity times the price, rounded to cents.</summary>
    public Money Amount => Rounding.ToCents(Quantity * UnitPrice.ToEuros());
}

/// <summary>An invoice as the owner fills it in, before it is checked, numbered and booked.</summary>
/// <param name="InvoiceDate">The day of the invoice.</param>
/// <param name="DeliveryDate">The day the service was done, which decides the VAT rate and the date of the voucher.</param>
/// <param name="CustomerName">The customer's name.</param>
/// <param name="CustomerAddress">The customer's address, one line per row.</param>
/// <param name="Rows">What was sold, in the order of the invoice.</param>
/// <param name="Note">More information for the customer, such as the customer's reference, or null for none.</param>
public sealed record InvoiceDraft(
    DateOnly InvoiceDate,
    DateOnly DeliveryDate,
    string CustomerName,
    string CustomerAddress,
    IReadOnlyList<InvoiceRow> Rows,
    string? Note);

/// <summary>Why an invoice cannot be made. The user interface turns these into Swedish text.</summary>
public enum InvoiceErrorKind
{
    MissingCustomerName,

    MissingCustomerAddress,

    NoRows,

    /// <summary>A row says nothing about what was sold.</summary>
    MissingDescription,

    /// <summary>A row's quantity is zero or less. A credit note is not supported yet (docs/plan.md).</summary>
    QuantityNotPositive,

    /// <summary>A row's price is zero or less.</summary>
    PriceNotPositive,

    /// <summary>A row's amount is larger than any amount that can be typed (<see cref="NumberText.MaxTyped"/>).</summary>
    AmountTooLarge,

    /// <summary>The service is done after the invoice date. An invoice in advance is not supported (docs/regler.md).</summary>
    DeliveryAfterInvoiceDate,

    /// <summary>The invoice date is more than <see cref="Invoice.MaxDaysToInvoice"/> days after the delivery date.</summary>
    InvoiceDateTooLate,

    /// <summary>The delivery date, which is the date of the voucher, is not in the fiscal year.</summary>
    DeliveryDateOutsideFiscalYear,

    /// <summary>The VAT rate table has no rate for the delivery date.</summary>
    NoVatRateForDate,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="RowIndex">The row concerned, counted from 0, when the error is about one row.</param>
public sealed record InvoiceError(InvoiceErrorKind Kind, int? RowIndex = null);

public sealed record InvoiceResult
{
    private InvoiceResult(Invoice? invoice, IReadOnlyList<InvoiceError> errors)
    {
        Invoice = invoice;
        Errors = errors;
    }

    public Invoice? Invoice { get; }

    public IReadOnlyList<InvoiceError> Errors { get; }

    public bool Succeeded => Invoice is not null;

    internal static InvoiceResult Made(Invoice invoice) => new(invoice, []);

    internal static InvoiceResult Refused(IReadOnlyList<InvoiceError> errors) => new(null, errors);
}

/// <summary>
/// A checked invoice with its sums: what the PDF shows and the voucher books. It sells services with Finnish VAT at the
/// general rate, which is what the company sells in Finland, Åland included, to companies and to people (docs/regler.md,
/// Fakturor). The prices are with VAT, so the VAT is computed on the total and rounded once, as the Tax Administration's
/// guidance on invoices says.
/// </summary>
public sealed record Invoice
{
    /// <summary>
    /// The most days from the delivery date to the invoice date: about a year. An invoice made later than that is more
    /// likely a mistyped year.
    /// </summary>
    public const int MaxDaysToInvoice = 366;

    private Invoice(InvoiceDraft draft, CompanySettings seller, InvoiceSettings terms, decimal vatPercent)
    {
        Draft = draft;
        Seller = seller;
        Terms = terms;
        VatPercent = vatPercent;
        DueDate = draft.InvoiceDate.AddDays(terms.PaymentTermDays);
        Total = Money.Sum(draft.Rows.Select(row => row.Amount));
        Vat = VatAmounts.IncludedIn(Total, vatPercent);
    }

    public InvoiceDraft Draft { get; }

    /// <summary>The company's settings when the invoice was made: its name, FO-nummer, VAT accounts and invoicing.</summary>
    public CompanySettings Seller { get; }

    /// <summary>The invoicing part of <see cref="Seller"/>: the address, the bank details, the term and the accounts.</summary>
    public InvoiceSettings Terms { get; }

    /// <summary>The general VAT rate on the delivery date.</summary>
    public decimal VatPercent { get; }

    /// <summary>The last day to pay: the invoice date and the payment term.</summary>
    public DateOnly DueDate { get; }

    /// <summary>What the customer pays: the sum of the rows, with VAT.</summary>
    public Money Total { get; }

    /// <summary>The VAT included in the total.</summary>
    public Money Vat { get; }

    /// <summary>The total without VAT: the tax base (skattegrund).</summary>
    public Money TaxBase => Total - Vat;

    /// <summary>
    /// The price of one of a row without VAT, which an invoice must show. It is computed from the price with VAT and
    /// rounded to cents only to be shown: the sums come from the prices with VAT.
    /// </summary>
    public Money UnitPriceWithoutVat(InvoiceRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.UnitPrice - VatAmounts.IncludedIn(row.UnitPrice, VatPercent);
    }

    /// <summary>
    /// Checks an invoice that the company makes in a fiscal year and computes its sums.
    /// </summary>
    /// <param name="draft">The invoice as the owner filled it in.</param>
    /// <param name="seller">The company's settings, with their invoicing part filled in and checked.</param>
    /// <param name="year">The fiscal year that the invoice is booked in.</param>
    /// <param name="rates">The VAT rates.</param>
    /// <exception cref="ArgumentException">The settings have no invoicing part.</exception>
    public static InvoiceResult Prepare(InvoiceDraft draft, CompanySettings seller, FiscalYear year, VatRateTable rates)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(seller);
        ArgumentNullException.ThrowIfNull(year);
        ArgumentNullException.ThrowIfNull(rates);
        var terms = seller.Invoicing ?? throw new ArgumentException("The settings have no invoicing.", nameof(seller));

        var errors = CustomerErrors(draft).Concat(RowErrors(draft.Rows)).Concat(DateErrors(draft, year, terms)).ToList();
        decimal percent = 0;
        if (year.Contains(draft.DeliveryDate) && !rates.TryGetPercent(VatRateKind.General, draft.DeliveryDate, out percent))
        {
            errors.Add(new InvoiceError(InvoiceErrorKind.NoVatRateForDate));
        }

        return errors.Count > 0 ? InvoiceResult.Refused(errors) : InvoiceResult.Made(new Invoice(draft, seller, terms, percent));
    }

    /// <summary>
    /// The voucher of the invoice: the sale on the delivery date, with VAT owed on it, against the receivables. It is
    /// built as the receipt form builds a sale, so VAT is computed in one place.
    /// </summary>
    /// <param name="description">The voucher's description, such as the invoice number and the customer.</param>
    /// <param name="chart">The chart of accounts.</param>
    /// <param name="rates">The VAT rates that the invoice was prepared with.</param>
    public EntryResult Voucher(string description, ChartOfAccounts chart, VatRateTable rates) => SimpleEntryBuilder.Build(
        new SimpleEntry(
            Draft.DeliveryDate,
            description,
            Total,
            Terms.SalesAccountNumber,
            Terms.ReceivablesAccountNumber,
            VatCode.DomesticSale),
        chart,
        Seller.Vat,
        rates);

    private static IEnumerable<InvoiceError> CustomerErrors(InvoiceDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.CustomerName))
        {
            yield return new InvoiceError(InvoiceErrorKind.MissingCustomerName);
        }

        if (string.IsNullOrWhiteSpace(draft.CustomerAddress))
        {
            yield return new InvoiceError(InvoiceErrorKind.MissingCustomerAddress);
        }
    }

    private static IEnumerable<InvoiceError> RowErrors(IReadOnlyList<InvoiceRow> rows)
    {
        if (rows.Count == 0)
        {
            yield return new InvoiceError(InvoiceErrorKind.NoRows);
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Description))
            {
                yield return new InvoiceError(InvoiceErrorKind.MissingDescription, i);
            }

            if (row.Quantity <= 0)
            {
                yield return new InvoiceError(InvoiceErrorKind.QuantityNotPositive, i);
            }

            if (!row.UnitPrice.IsPositive)
            {
                yield return new InvoiceError(InvoiceErrorKind.PriceNotPositive, i);
            }
            else if (row.Quantity * row.UnitPrice.ToEuros() > NumberText.MaxTyped)
            {
                yield return new InvoiceError(InvoiceErrorKind.AmountTooLarge, i);
            }
        }
    }

    /// <summary>
    /// The service must be done in the fiscal year, since the voucher gets its date, and by the invoice date. The days
    /// are counted by their numbers, so that a date at the end of the calendar gives an error and not an overflow.
    /// </summary>
    private static IEnumerable<InvoiceError> DateErrors(InvoiceDraft draft, FiscalYear year, InvoiceSettings terms)
    {
        if (!year.Contains(draft.DeliveryDate))
        {
            yield return new InvoiceError(InvoiceErrorKind.DeliveryDateOutsideFiscalYear);
        }

        var daysToInvoice = draft.InvoiceDate.DayNumber - draft.DeliveryDate.DayNumber;
        if (daysToInvoice < 0)
        {
            yield return new InvoiceError(InvoiceErrorKind.DeliveryAfterInvoiceDate);
        }
        else if (daysToInvoice > MaxDaysToInvoice || draft.InvoiceDate.DayNumber > DateOnly.MaxValue.DayNumber - terms.PaymentTermDays)
        {
            yield return new InvoiceError(InvoiceErrorKind.InvoiceDateTooLate);
        }
    }
}
