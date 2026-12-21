using System.Globalization;
using System.Text;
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
public sealed record PdfError(PdfErrorKind Kind, Rune? Character = null);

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
    private const double NameSize = 14;

    // The columns of the rows: the description from the margin, and the numbers ending at each edge.
    private const double DescriptionWidth = 240;
    private const double QuantityEdge = 330;
    private const double UnitPriceEdge = 435;
    private const double VatRateEdge = 480;

    // The facts at the top right, and the labels and values of the sums.
    private const double FactsLeft = 330;
    private const double FactValues = 430;
    private const double PaymentValues = Margin + 90;

    // How wide the texts at the left of the facts can be, such as the seller's address, with some space before the facts.
    private const double LeftOfFactsWidth = FactsLeft - Margin - 20;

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
        var fits = new InvoiceLayout(page, invoice, number?.ToString(CultureInfo.InvariantCulture) ?? texts.Preview, texts).Draw();
        if (page.MissingCharacter is { } character)
        {
            return PdfResult.Failed(new PdfError(PdfErrorKind.UnsupportedCharacter, character));
        }

        return fits ? PdfResult.Written(page.ToPdf()) : PdfResult.Failed(new PdfError(PdfErrorKind.DoesNotFitOnOnePage));
    }

    /// <summary>Where each part of an invoice goes on the page, from the top down.</summary>
    private sealed class InvoiceLayout(PdfPage page, Invoice invoice, string numberText, InvoicePdfTexts texts)
    {
        private readonly InvoiceDraft _draft = invoice.Draft;
        private readonly InvoiceSettings _terms = invoice.Terms;
        private double _y = PdfPage.Height - Margin;

        /// <summary>Draws the whole invoice, also what falls below the page. Returns false when something does.</summary>
        public bool Draw()
        {
            DrawHeader();
            DrawCustomer();
            DrawRows();
            DrawSums();
            DrawPayment();
            return _y >= Margin;
        }

        /// <summary>
        /// The seller at the left and the invoice's number and dates at the right, side by side. The seller's texts wrap
        /// before the facts.
        /// </summary>
        private void DrawHeader()
        {
            var top = _y;
            _y = top - NameSize;
            foreach (var line in PdfPage.Wrap(invoice.Seller.CompanyName, PdfFont.Bold, NameSize, LeftOfFactsWidth))
            {
                page.Text(Margin, _y, PdfFont.Bold, NameSize, line);
                _y -= Leading + 2;
            }

            WriteLines(Margin, _terms.Address, LeftOfFactsWidth);
            WriteLine(Margin, Format(texts.BusinessId, invoice.Seller.BusinessId));
            if (_terms.Contact is { } contact)
            {
                WriteLines(Margin, contact, LeftOfFactsWidth);
            }

            var sellerBottom = _y;
            _y = top;
            page.Text(FactsLeft, _y - 18, PdfFont.Bold, 18, texts.Title);
            _y -= 18 + Leading + 4;
            WriteFact(texts.Number, numberText);
            WriteFact(texts.InvoiceDate, DateText.Format(_draft.InvoiceDate));
            WriteFact(texts.DeliveryDate, DateText.Format(_draft.DeliveryDate));
            WriteFact(texts.DueDate, DateText.Format(invoice.DueDate));
            WriteFact(texts.PaymentTerm, Format(texts.PaymentTermDays, _terms.PaymentTermDays));
            _y = Math.Min(_y, sellerBottom) - 2 * Leading;
        }

        private void DrawCustomer()
        {
            WriteLine(Margin, texts.Customer, PdfFont.Bold);
            WriteLines(Margin, _draft.CustomerName, LeftOfFactsWidth);
            WriteLines(Margin, _draft.CustomerAddress, LeftOfFactsWidth);
            if (_draft.Note is { } note)
            {
                _y -= Leading / 2;
                WriteLine(Margin, texts.Note, PdfFont.Bold);
                WriteLines(Margin, note, Right - Margin);
            }

            _y -= 1.5 * Leading;
        }

        /// <summary>The rows under a header, each with its description wrapped in its column and its numbers on its first line.</summary>
        private void DrawRows()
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
                page.TextEndingAt(QuantityEdge, _y, PdfFont.Regular, TextSize, NumberText.Compact(row.Quantity));
                page.TextEndingAt(UnitPriceEdge, _y, PdfFont.Regular, TextSize, Euros(invoice.Sums.UnitPriceWithoutVat(row)));
                page.TextEndingAt(VatRateEdge, _y, PdfFont.Regular, TextSize, Percent(invoice.Sums.VatPercent));
                page.TextEndingAt(Right, _y, PdfFont.Regular, TextSize, Euros(AmountOf(row)));
                WriteLines(Margin, row.Description, DescriptionWidth);
                _y -= 3;
            }

            _y += Leading - 6;
            page.Line(Margin, _y, Right, _y, 0.5);
            _y -= Leading + 3;
        }

        private void DrawSums()
        {
            WriteSum(texts.TaxBase, invoice.Sums.TaxBase, PdfFont.Regular);
            WriteSum(Format(texts.Vat, Percent(invoice.Sums.VatPercent)), invoice.Sums.Vat, PdfFont.Regular);
            WriteSum(texts.Total, invoice.Sums.Total, PdfFont.Bold);
            _y -= 2 * Leading;
        }

        /// <summary>What the customer needs to pay: to whom and where, with which message, by when and how much.</summary>
        private void DrawPayment()
        {
            WriteLine(Margin, texts.PaymentDetails, PdfFont.Bold);
            WritePaymentFact(texts.Recipient, invoice.Seller.CompanyName, PdfFont.Regular);
            WritePaymentFact(texts.Iban, BankAccounts.FormatIban(_terms.Iban), PdfFont.Regular);
            if (_terms.Bic is { } bic)
            {
                WritePaymentFact(texts.Bic, bic, PdfFont.Regular);
            }

            WritePaymentFact(texts.Message, numberText, PdfFont.Regular);
            WritePaymentFact(texts.DueDate, DateText.Format(invoice.DueDate), PdfFont.Regular);
            WritePaymentFact(texts.Total, Euros(invoice.Sums.Total), PdfFont.Bold);
        }

        private void WriteLine(double x, string text, PdfFont font = PdfFont.Regular)
        {
            page.Text(x, _y, font, TextSize, text);
            _y -= Leading;
        }

        private void WriteLines(double x, string text, double width)
        {
            foreach (var line in PdfPage.Wrap(text, PdfFont.Regular, TextSize, width))
            {
                WriteLine(x, line);
            }
        }

        private void WriteFact(string label, string value)
        {
            page.Text(FactsLeft, _y, PdfFont.Regular, LabelSize, label);
            page.Text(FactValues, _y, PdfFont.Regular, TextSize, value);
            _y -= Leading + 1;
        }

        private void WriteSum(string label, Money amount, PdfFont font)
        {
            page.Text(FactsLeft, _y, font, TextSize, label);
            page.TextEndingAt(Right, _y, font, TextSize, Euros(amount));
            _y -= Leading + 2;
        }

        private void WritePaymentFact(string label, string value, PdfFont font)
        {
            page.Text(Margin, _y, PdfFont.Regular, LabelSize, label);
            page.Text(PaymentValues, _y, font, TextSize, value);
            _y -= Leading;
        }

        private string Euros(Money amount) => Format(texts.Euros, amount);

        /// <summary>The amount of a row, which every row of an invoice has, since an invoice refuses a row too large for one.</summary>
        private static Money AmountOf(InvoiceRow row) =>
            row.Amount ?? throw new InvalidOperationException("An invoice has a row without an amount.");

        private string Percent(decimal percent) => Format(texts.Percent, NumberText.Compact(percent));

        private static string Format(string text, object? value) => string.Format(CultureInfo.InvariantCulture, text, value);
    }
}
