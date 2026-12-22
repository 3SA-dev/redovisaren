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
    /// <summary>
    /// The row's amount with VAT: the quantity times the price, rounded to cents. It is null when it is larger, either
    /// way, than any amount that can be typed (<see cref="NumberText.MaxTyped"/>), and an invoice refuses such a row:
    /// the amount might not fit in a <see cref="Money"/>, and the amounts of an invoice must add up without overflow.
    /// </summary>
    public Money? Amount
    {
        get
        {
            var euros = Quantity * UnitPrice.ToEuros();
            return Math.Abs(euros) <= NumberText.MaxTyped ? Rounding.ToCents(euros) : null;
        }
    }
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

    /// <summary>The VAT rate table has no rate for the delivery date, which is in the fiscal year.</summary>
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
/// Fakturor). See <see cref="InvoiceSums"/> for how the VAT is computed.
/// </summary>
public sealed record Invoice
{
    /// <summary>
    /// The most days from the delivery date to the invoice date: about a year. An invoice made later than that is more
    /// likely a mistyped year.
    /// </summary>
    public const int MaxDaysToInvoice = 366;

    /// <summary>The VAT code that the voucher of an invoice books the sale with: a sale with Finnish VAT.</summary>
    public const VatCode SaleVatCode = VatCode.DomesticSale;

    // The rates that the invoice was prepared with, which its voucher is booked with.
    private readonly VatRateTable _rates;

    private Invoice(InvoiceDraft draft, CompanySettings seller, InvoiceSettings terms, InvoiceSums sums, VatRateTable rates)
    {
        Draft = draft;
        Seller = seller;
        Terms = terms;
        Sums = sums;
        DueDate = draft.InvoiceDate.AddDays(terms.PaymentTermDays);
        _rates = rates;
    }

    public InvoiceDraft Draft { get; }

    /// <summary>The company's settings when the invoice was made: its name, FO-nummer, VAT accounts and invoicing.</summary>
    public CompanySettings Seller { get; }

    /// <summary>The invoicing part of <see cref="Seller"/>: the address, the bank details, the term and the accounts.</summary>
    public InvoiceSettings Terms { get; }

    /// <summary>The total, the VAT and the tax base, at the rate of the delivery date.</summary>
    public InvoiceSums Sums { get; }

    /// <summary>The last day to pay: the invoice date and the payment term.</summary>
    public DateOnly DueDate { get; }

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

        List<InvoiceError> errors = [.. CustomerErrors(draft), .. RowErrors(draft.Rows), .. DateErrors(draft, year, terms, rates)];

        // A row too large for an amount and a day without a rate are refused, so the sums are known when nothing is.
        var sums = InvoiceSums.On(draft.DeliveryDate, draft.Rows, rates);
        return sums is not null && errors.Count == 0
            ? InvoiceResult.Made(new Invoice(draft, seller, terms, sums, rates))
            : InvoiceResult.Refused(errors);
    }

    /// <summary>
    /// The voucher of the invoice: the sale on the delivery date, with VAT owed on it, against the receivables. It is
    /// built as the receipt form builds a sale, with the rates that the invoice was prepared with, so VAT is computed in
    /// one place.
    /// </summary>
    /// <param name="description">The voucher's description, such as the invoice number and the customer.</param>
    /// <param name="chart">The chart of accounts.</param>
    public EntryResult Voucher(string description, ChartOfAccounts chart) => SimpleEntryBuilder.Build(
        new SimpleEntry(
            Draft.DeliveryDate,
            description,
            Sums.Total,
            Terms.SalesAccountNumber,
            Terms.ReceivablesAccountNumber,
            SaleVatCode,
            InvoiceSums.RateKind),
        chart,
        Seller.Vat,
        _rates);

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
            else if (row.Amount is null)
            {
                yield return new InvoiceError(InvoiceErrorKind.AmountTooLarge, i);
            }
        }
    }

    /// <summary>
    /// The service must be done in the fiscal year, since the voucher gets its date, on a day with a VAT rate, and by the
    /// invoice date. The days are counted by their numbers, so that a date at the end of the calendar gives an error and
    /// not an overflow.
    /// </summary>
    private static IEnumerable<InvoiceError> DateErrors(InvoiceDraft draft, FiscalYear year, InvoiceSettings terms, VatRateTable rates)
    {
        // A date outside the fiscal year is an error already, which a missing rate would only repeat.
        if (!year.Contains(draft.DeliveryDate))
        {
            yield return new InvoiceError(InvoiceErrorKind.DeliveryDateOutsideFiscalYear);
        }
        else if (!rates.TryGetPercent(InvoiceSums.RateKind, draft.DeliveryDate, out _))
        {
            yield return new InvoiceError(InvoiceErrorKind.NoVatRateForDate);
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
