using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Invoicing;

namespace Redovisaren.Storage;

/// <summary>A made invoice, as the list of invoices shows it.</summary>
/// <param name="Number">The invoice's number.</param>
/// <param name="InvoiceDate">The day of the invoice.</param>
/// <param name="DeliveryDate">The day the service was done, which is the date of the voucher.</param>
/// <param name="DueDate">The last day to pay.</param>
/// <param name="CustomerName">The customer's name.</param>
/// <param name="CustomerAddress">The customer's address, one line per row.</param>
/// <param name="Total">What the customer pays, with VAT.</param>
/// <param name="Voucher">The voucher that booked the sale.</param>
/// <param name="DocumentId">The invoice's PDF, which is the voucher's document.</param>
public sealed record InvoiceInfo(
    int Number,
    DateOnly InvoiceDate,
    DateOnly DeliveryDate,
    DateOnly DueDate,
    string CustomerName,
    string CustomerAddress,
    Money Total,
    VoucherReference Voucher,
    long DocumentId);

// The invoices: each with its voucher and its PDF.
public sealed partial class BookkeepingFile
{
    /// <summary>The invoices, by number. A file from before invoices has none.</summary>
    public IReadOnlyList<InvoiceInfo> Invoices()
    {
        if (!FileHas(Schema.FirstVersionWithInvoices))
        {
            return [];
        }

        return Query(
            """
            SELECT i.number, i.invoice_date, i.delivery_date, i.due_date, i.customer_name, i.customer_address, i.total_cents,
                   fy.start_date, i.voucher_number, i.attachment_id
            FROM invoice i
            JOIN fiscal_year fy ON fy.id = i.fiscal_year_id
            ORDER BY i.number
            """,
            row => new InvoiceInfo(
                row.GetInt32(0),
                row.GetFieldValue<DateOnly>(1),
                row.GetFieldValue<DateOnly>(2),
                row.GetFieldValue<DateOnly>(3),
                row.GetString(4),
                row.GetString(5),
                new Money(row.GetInt64(6)),
                new VoucherReference(row.GetFieldValue<DateOnly>(7), row.GetInt32(8)),
                row.GetInt64(9)));
    }

    /// <summary>The newest invoice's number, or null before the first invoice. A file from before invoices has none.</summary>
    public int? NewestInvoiceNumber() => FileHas(Schema.FirstVersionWithInvoices)
        ? Query("SELECT MAX(number) FROM invoice", row => row.IsDBNull(0) ? (int?)null : row.GetInt32(0)).Single()
        : null;

    /// <summary>
    /// The number of the next invoice: the one after the newest invoice's, or before the first invoice the first number
    /// in the settings.
    /// </summary>
    /// <exception cref="InvalidOperationException">There are no invoices and the settings have no invoicing.</exception>
    public int NextInvoiceNumber() =>
        NewestInvoiceNumber() + 1
        ?? ReadInvoicing()?.FirstNumber
        ?? throw new InvalidOperationException("The settings have no invoicing.");

    /// <summary>
    /// Makes an invoice: stores its PDF as a document, books its voucher with the PDF as its underlag, and keeps the
    /// invoice, all in one transaction (CLAUDE.md rules 7 and 8). On refusal nothing is written. A made invoice is never
    /// changed or removed.
    /// </summary>
    /// <param name="year">The fiscal year that the voucher is booked in.</param>
    /// <param name="number">The invoice's number, which the PDF shows: <see cref="NextInvoiceNumber"/>.</param>
    /// <param name="invoice">The invoice.</param>
    /// <param name="voucher">The invoice's voucher (see <see cref="Invoice.Voucher"/>).</param>
    /// <param name="fileName">The name of the PDF file.</param>
    /// <param name="pdf">The invoice as a PDF file with its number.</param>
    /// <exception cref="ArgumentException">The number is not the next one.</exception>
    /// <exception cref="DocumentFileException">The file is not a PDF file that can be a document.</exception>
    public BookingResult CreateInvoice(FiscalYear year, int number, Invoice invoice, VoucherDraft voucher, string fileName, byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(voucher);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(pdf);
        var next = NextInvoiceNumber();
        if (number != next)
        {
            throw new ArgumentException($"The next invoice has number {next}, not {number}.", nameof(number));
        }

        var contentType = DocumentFiles.Check(fileName, pdf.Length);
        var (yearId, ledger) = ReadBooks(year);
        var result = ledger.Book(voucher);
        if (result.Voucher is Voucher booked)
        {
            Write(transaction =>
            {
                var documentId = InsertDocument(transaction, fileName, contentType, DocumentFiles.Fingerprint(pdf), pdf);
                InsertVoucher(transaction, yearId, booked, [documentId]);
                InsertInvoice(transaction, number, invoice, (yearId, booked.Number), documentId);
            });
        }

        return result;
    }

    private void InsertInvoice(SqliteTransaction transaction, int number, Invoice invoice, (long YearId, int Number) voucher, long documentId) => Execute(
        transaction,
        """
        INSERT INTO invoice (number, invoice_date, delivery_date, due_date, customer_name, customer_address, total_cents,
                             fiscal_year_id, voucher_number, attachment_id)
        VALUES ($number, $invoice_date, $delivery_date, $due_date, $name, $address, $total, $year, $voucher, $document)
        """,
        ("$number", number),
        ("$invoice_date", invoice.Draft.InvoiceDate),
        ("$delivery_date", invoice.Draft.DeliveryDate),
        ("$due_date", invoice.DueDate),
        ("$name", invoice.Draft.CustomerName),
        ("$address", invoice.Draft.CustomerAddress),
        ("$total", invoice.Sums.Total.Cents),
        ("$year", voucher.YearId),
        ("$voucher", voucher.Number),
        ("$document", documentId));
}
