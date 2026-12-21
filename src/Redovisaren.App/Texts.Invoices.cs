using System.Globalization;
using System.Text;
using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Invoicing;
using Redovisaren.Pdf;

namespace Redovisaren.App;

// What belongs to invoices: why one cannot be made, and the words on the PDF.
public static partial class Texts
{
    /// <summary>The words on an invoice, from the program's texts, so that the PDF says what the pages say.</summary>
    public static InvoicePdfTexts InvoicePdf { get; } = new()
    {
        Title = Strings.InvoiceTitle,
        Preview = Strings.InvoicePreview,
        Number = Strings.InvoiceNumberColumn,
        InvoiceDate = Strings.InvoiceDateColumn,
        DeliveryDate = Strings.DeliveryDateColumn,
        DueDate = Strings.DueDateColumn,
        PaymentTerm = Strings.PaymentTermColumn,
        PaymentTermDays = Strings.PaymentTermDays,
        BusinessId = Strings.BusinessIdOnInvoice,
        Customer = Strings.CustomerColumn,
        Note = Strings.InvoiceNoteColumn,
        Description = Strings.DescriptionColumn,
        Quantity = Strings.QuantityColumn,
        UnitPrice = Strings.UnitPriceWithoutVatColumn,
        VatRate = Strings.VatRateColumn,
        Amount = Strings.InvoiceAmountColumn,
        TaxBase = Strings.TaxBaseRow,
        Vat = Strings.VatRow,
        Total = Strings.InvoiceTotalRow,
        PaymentDetails = Strings.PaymentDetailsHeading,
        Recipient = Strings.RecipientColumn,
        Iban = Strings.IbanColumn,
        Bic = Strings.BicColumn,
        Message = Strings.PaymentMessageColumn,
        Euros = Strings.Euros,
        Percent = Strings.Percent,
    };

    /// <summary>The line of an invoice's VAT, with its rate: "Moms 25,5 %".</summary>
    public static string VatRow(decimal percent) => Format(Strings.VatRow, Percent(percent));

    /// <summary>Why an invoice cannot be made, said next to the field or the row that it is about.</summary>
    /// <param name="error">What is wrong.</param>
    /// <param name="year">The fiscal year that the invoice is booked in.</param>
    public static string InvoiceError(InvoiceError error, FiscalYear year) => error.Kind switch
    {
        InvoiceErrorKind.MissingCustomerName => Strings.InvoiceMissingCustomerName,
        InvoiceErrorKind.MissingCustomerAddress => Strings.InvoiceMissingCustomerAddress,
        InvoiceErrorKind.NoRows => Strings.InvoiceNoRows,
        InvoiceErrorKind.MissingDescription => Strings.InvoiceMissingDescription,
        InvoiceErrorKind.QuantityNotPositive => Strings.InvoiceQuantityNotPositive,
        InvoiceErrorKind.PriceNotPositive => Strings.InvoicePriceNotPositive,
        InvoiceErrorKind.AmountTooLarge => Strings.InvoiceAmountTooLarge,
        InvoiceErrorKind.DeliveryAfterInvoiceDate => Strings.InvoiceDeliveryAfterInvoiceDate,
        InvoiceErrorKind.InvoiceDateTooLate => Strings.InvoiceDateTooLate,
        InvoiceErrorKind.DeliveryDateOutsideFiscalYear => Format(Strings.InvoiceDeliveryDateOutsideFiscalYear, Period(year)),
        InvoiceErrorKind.NoVatRateForDate => Strings.NoVatRateForDate,
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>Why an invoice could not be written as a PDF, said next to the buttons.</summary>
    public static string PdfError(PdfError error) => error.Kind switch
    {
        PdfErrorKind.UnsupportedCharacter => Format(Strings.PdfUnsupportedCharacter, CharacterName(error.Character ?? "")),
        PdfErrorKind.DoesNotFitOnOnePage => Strings.PdfDoesNotFitOnOnePage,
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    /// <summary>
    /// A character as a sentence names it: in quotes, as in ”Ł”, or by its code, as in U+0009, when it cannot be seen,
    /// such as a tab copied from a spreadsheet.
    /// </summary>
    private static string CharacterName(string character)
    {
        if (!Rune.TryGetRuneAt(character, 0, out var rune))
        {
            return character;
        }

        var seen = Rune.IsLetterOrDigit(rune) || Rune.IsPunctuation(rune) || Rune.IsSymbol(rune);
        return seen ? $"”{character}”" : string.Create(CultureInfo.InvariantCulture, $"U+{rune.Value:X4}");
    }
}
