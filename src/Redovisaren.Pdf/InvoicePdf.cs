using System.Globalization;
using Redovisaren.Core;
using Redovisaren.Core.Invoicing;

namespace Redovisaren.Pdf;

/// <summary>
/// The words on an invoice. The program gives them in Swedish from its texts, so that all text that people see is in one
/// place. A text with {0} gets a value there.
/// </summary>
public sealed record InvoicePdfTexts
{
    /// <summary>The heading, "Faktura".</summary>
    public required string Title { get; init; }

    /// <summary>What a preview shows in place of the invoice number.</summary>
    public required string Preview { get; init; }

    public required string Number { get; init; }

    public required string InvoiceDate { get; init; }

    public required string DeliveryDate { get; init; }

    public required string DueDate { get; init; }

    public required string PaymentTerm { get; init; }

    /// <summary>The payment term, with the days as {0}.</summary>
    public required string PaymentTermDays { get; init; }

    /// <summary>The FO-nummer, with the number as {0}.</summary>
    public required string BusinessId { get; init; }

    public required string Customer { get; init; }

    public required string Note { get; init; }

    public required string Description { get; init; }

    public required string Quantity { get; init; }

    public required string UnitPrice { get; init; }

    public required string VatRate { get; init; }

    public required string Amount { get; init; }

    public required string TaxBase { get; init; }

    /// <summary>The VAT of the invoice, with the rate as {0}.</summary>
    public required string Vat { get; init; }

    public required string Total { get; init; }

    public required string PaymentDetails { get; init; }

    public required string Recipient { get; init; }

    public required string Iban { get; init; }

    public required string Bic { get; init; }

    public required string Message { get; init; }

    /// <summary>An amount in euros, with the amount as {0}.</summary>
    public required string Euros { get; init; }

    /// <summary>A percentage, with the number as {0}.</summary>
    public required string Percent { get; init; }
}

/// <summary>Why an invoice cannot be written as a PDF. The user interface turns these into Swedish text.</summary>
public enum PdfErrorKind
{
    /// <summary>A text has a character that the standard fonts do not have (see <see cref="WinAnsi"/>).</summary>
    UnsupportedCharacter,

    /// <summary>The invoice needs more than one page, which is not supported yet.</summary>
    DoesNotFitOnOnePage,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="Character">For <see cref="PdfErrorKind.UnsupportedCharacter"/>: the character.</param>
public sealed record PdfError(PdfErrorKind Kind, string? Character = null);

public sealed record PdfResult
{
    private PdfResult(byte[]? file, PdfError? error)
    {
        File = file;
        Error = error;
    }

    /// <summary>The PDF file, or null when it could not be written.</summary>
    public byte[]? File { get; }

    public PdfError? Error { get; }

    public bool Succeeded => File is not null;

    internal static PdfResult Written(byte[] file) => new(file, null);

    internal static PdfResult Failed(PdfError error) => new(null, error);
}

/// <summary>
/// Writes an invoice as a one-page PDF with everything that the law asks of an invoice (docs/regler.md, Fakturor): the
/// seller with its address and FO-nummer at the top left, the number and the dates at the top right, the customer, the
/// rows with the unit price without VAT and the rate, the sums, and what the customer needs to pay.
/// </summary>
public static class InvoicePdf
{
    private const double Margin = 56.69;
    private const double Right = PdfPage.Width - Margin;
    private const double TextSize = 10;
    private const double LabelSize = 9;
    private const double Leading = 13;

    // The columns of the rows: the description from the margin, and the numbers ending at each edge.
    private const double DescriptionWidth = 240;
    private const double QuantityEdge = 330;
    private const double UnitPriceEdge = 435;
    private const double VatRateEdge = 480;

    // The facts at the top right, and the labels and values of the sums.
    private const double FactsLeft = 330;
    private const double FactValues = 430;
    private const double PaymentValues = Margin + 90;

    /// <summary>
    /// Writes an invoice. Without a number it is a preview, which says so where the number would be.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="number">The invoice's number, or null for a preview.</param>
    /// <param name="texts">The words on the invoice.</param>
    public static PdfResult Write(Invoice invoice, int? number, InvoicePdfTexts texts)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(texts);
        var page = new PdfPage();
        var fits = new InvoiceLayout(invoice, number?.ToString(CultureInfo.InvariantCulture) ?? texts.Preview, texts).Draw(page);
        if (page.MissingCharacter is { } character)
        {
            return PdfResult.Failed(new PdfError(PdfErrorKind.UnsupportedCharacter, character));
        }

        return fits ? PdfResult.Written(page.ToPdf()) : PdfResult.Failed(new PdfError(PdfErrorKind.DoesNotFitOnOnePage));
    }

    /// <summary>Where each part of an invoice goes on the page, from the top down.</summary>
    private sealed class InvoiceLayout(Invoice invoice, string numberText, InvoicePdfTexts texts)
    {
        private readonly InvoiceDraft _draft = invoice.Draft;
        private readonly InvoiceSettings _terms = invoice.Terms;
        private double _y = PdfPage.Height - Margin;

        /// <summary>Draws the whole invoice, also what falls below the page. Returns false when something does.</summary>
        public bool Draw(PdfPage page)
        {
            DrawHeader(page);
            DrawCustomer(page);
            DrawRows(page);
            DrawSums(page);
            DrawPayment(page);
            return _y >= Margin;
        }

        /// <summary>The seller at the left and the invoice's number and dates at the right, side by side.</summary>
        private void DrawHeader(PdfPage page)
        {
            var top = _y;
            page.Text(Margin, top - 14, PdfFont.Bold, 14, invoice.Seller.CompanyName);
            _y = top - 14 - Leading - 2;
            WriteLines(page, Margin, _terms.Address, FactsLeft - Margin - 20);
            WriteLine(page, Margin, Format(texts.BusinessId, invoice.Seller.BusinessId));
            if (_terms.Contact is { } contact)
            {
                WriteLine(page, Margin, contact);
            }

            var sellerBottom = _y;
            _y = top;
            page.Text(FactsLeft, _y - 18, PdfFont.Bold, 18, texts.Title);
            _y -= 18 + Leading + 4;
            WriteFact(page, texts.Number, numberText);
            WriteFact(page, texts.InvoiceDate, DateText.Format(_draft.InvoiceDate));
            WriteFact(page, texts.DeliveryDate, DateText.Format(_draft.DeliveryDate));
            WriteFact(page, texts.DueDate, DateText.Format(invoice.DueDate));
            WriteFact(page, texts.PaymentTerm, Format(texts.PaymentTermDays, _terms.PaymentTermDays));
            _y = Math.Min(_y, sellerBottom) - 2 * Leading;
        }

        private void DrawCustomer(PdfPage page)
        {
            WriteLine(page, Margin, texts.Customer, PdfFont.Bold);
            WriteLines(page, Margin, _draft.CustomerName, FactsLeft - Margin - 20);
            WriteLines(page, Margin, _draft.CustomerAddress, FactsLeft - Margin - 20);
            if (_draft.Note is { } note)
            {
                _y -= Leading / 2;
                WriteLine(page, Margin, texts.Note, PdfFont.Bold);
                WriteLines(page, Margin, note, Right - Margin);
            }

            _y -= 1.5 * Leading;
        }

        /// <summary>The rows under a header, each with its description wrapped in its column and its numbers on its first line.</summary>
        private void DrawRows(PdfPage page)
        {
            page.Text(Margin, _y, PdfFont.Bold, LabelSize, texts.Description);
            page.TextEndingAt(QuantityEdge, _y, PdfFont.Bold, LabelSize, texts.Quantity);
            page.TextEndingAt(UnitPriceEdge, _y, PdfFont.Bold, LabelSize, texts.UnitPrice);
            page.TextEndingAt(VatRateEdge, _y, PdfFont.Bold, LabelSize, texts.VatRate);
            page.TextEndingAt(Right, _y, PdfFont.Bold, LabelSize, texts.Amount);
            _y -= 5;
            page.Line(Margin, _y, Right, _y, 0.5);
            _y -= Leading + 1;

            foreach (var row in _draft.Rows)
            {
                page.TextEndingAt(QuantityEdge, _y, PdfFont.Regular, TextSize, NumberText.Format(row.Quantity, "0.##"));
                page.TextEndingAt(UnitPriceEdge, _y, PdfFont.Regular, TextSize, Euros(invoice.Sums.UnitPriceWithoutVat(row)));
                page.TextEndingAt(VatRateEdge, _y, PdfFont.Regular, TextSize, Percent(invoice.Sums.VatPercent));
                page.TextEndingAt(Right, _y, PdfFont.Regular, TextSize, Euros(AmountOf(row)));
                WriteLines(page, Margin, row.Description, DescriptionWidth);
                _y -= 3;
            }

            _y += Leading - 6;
            page.Line(Margin, _y, Right, _y, 0.5);
            _y -= Leading + 3;
        }

        private void DrawSums(PdfPage page)
        {
            WriteSum(page, texts.TaxBase, invoice.Sums.TaxBase, PdfFont.Regular);
            WriteSum(page, Format(texts.Vat, Percent(invoice.Sums.VatPercent)), invoice.Sums.Vat, PdfFont.Regular);
            WriteSum(page, texts.Total, invoice.Sums.Total, PdfFont.Bold);
            _y -= 2 * Leading;
        }

        /// <summary>What the customer needs to pay: to whom and where, with which message, by when and how much.</summary>
        private void DrawPayment(PdfPage page)
        {
            WriteLine(page, Margin, texts.PaymentDetails, PdfFont.Bold);
            WritePaymentFact(page, texts.Recipient, invoice.Seller.CompanyName, PdfFont.Regular);
            WritePaymentFact(page, texts.Iban, BankAccounts.FormatIban(_terms.Iban), PdfFont.Regular);
            if (_terms.Bic is { } bic)
            {
                WritePaymentFact(page, texts.Bic, bic, PdfFont.Regular);
            }

            WritePaymentFact(page, texts.Message, numberText, PdfFont.Regular);
            WritePaymentFact(page, texts.DueDate, DateText.Format(invoice.DueDate), PdfFont.Regular);
            WritePaymentFact(page, texts.Total, Euros(invoice.Sums.Total), PdfFont.Bold);
        }

        private void WriteLine(PdfPage page, double x, string text, PdfFont font = PdfFont.Regular)
        {
            page.Text(x, _y, font, TextSize, text);
            _y -= Leading;
        }

        private void WriteLines(PdfPage page, double x, string text, double width)
        {
            foreach (var line in PdfPage.Wrap(text, PdfFont.Regular, TextSize, width))
            {
                WriteLine(page, x, line);
            }
        }

        private void WriteFact(PdfPage page, string label, string value)
        {
            page.Text(FactsLeft, _y, PdfFont.Regular, LabelSize, label);
            page.Text(FactValues, _y, PdfFont.Regular, TextSize, value);
            _y -= Leading + 1;
        }

        private void WriteSum(PdfPage page, string label, Money amount, PdfFont font)
        {
            page.Text(FactsLeft, _y, font, TextSize, label);
            page.TextEndingAt(Right, _y, font, TextSize, Euros(amount));
            _y -= Leading + 2;
        }

        private void WritePaymentFact(PdfPage page, string label, string value, PdfFont font)
        {
            page.Text(Margin, _y, PdfFont.Regular, LabelSize, label);
            page.Text(PaymentValues, _y, font, TextSize, value);
            _y -= Leading;
        }

        private string Euros(Money amount) => Format(texts.Euros, amount);

        /// <summary>The amount of a row, which every row of an invoice has, since an invoice refuses a row too large for one.</summary>
        private static Money AmountOf(InvoiceRow row) =>
            row.Amount ?? throw new InvalidOperationException("An invoice has a row without an amount.");

        private string Percent(decimal percent) => Format(texts.Percent, NumberText.Format(percent, "0.##"));

        private static string Format(string text, object? value) => string.Format(CultureInfo.InvariantCulture, text, value);
    }
}
