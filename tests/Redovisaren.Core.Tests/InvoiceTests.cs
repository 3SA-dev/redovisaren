using Redovisaren.Core.Accounting;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;
using static Redovisaren.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class InvoiceTests
{
    [Fact]
    public void SplitsATotalWithVatIntoTheTaxBaseAndTheVat()
    {
        var invoice = Prepared(InvoiceDraft(Row(175.00m)));

        Assert.Equal(Euros(175.00m), invoice.Sums.Total);
        Assert.Equal(Euros(35.56m), invoice.Sums.Vat);
        Assert.Equal(Euros(139.44m), invoice.Sums.TaxBase);
        Assert.Equal(25.5m, invoice.Sums.VatPercent);
        Assert.Equal(Euros(139.44m), invoice.Sums.UnitPriceWithoutVat(invoice.Draft.Rows[0]));
    }

    /// <summary>
    /// Three rows of 1,00 € each have 0,2032 € of VAT, which is 0,20 € rounded, but the VAT of the invoice is rounded once
    /// on its total of 3,00 €: 0,6096 €, which is 0,61 €.
    /// </summary>
    [Fact]
    public void ComputesTheVatOnceOnTheTotalAndNotRowByRow()
    {
        var invoice = Prepared(InvoiceDraft(Row(1.00m), Row(1.00m), Row(1.00m)));

        Assert.Equal(Euros(0.61m), invoice.Sums.Vat);
        Assert.Equal(Euros(2.39m), invoice.Sums.TaxBase);
    }

    /// <summary>1,5 hours at 33,33 € is 49,995 €, half a cent, which is rounded away from zero to 50,00 €.</summary>
    [Fact]
    public void RoundsEachRowToCentsAfterMultiplyingTheQuantityByThePrice()
    {
        var invoice = Prepared(InvoiceDraft(Row(33.33m, quantity: 1.5m), Row(10.00m, quantity: 0.33m)));

        Assert.Equal([Euros(50.00m), Euros(3.30m)], invoice.Draft.Rows.Select(row => row.Amount));
        Assert.Equal(Euros(53.30m), invoice.Sums.Total);
    }

    [Fact]
    public void IsDueThePaymentTermAfterTheInvoiceDate()
    {
        var invoice = Prepared(InvoiceDraft());

        Assert.Equal(Date("2027-01-04"), invoice.DueDate);
    }

    /// <summary>The general rate rose from 24 % to 25,5 % on 1.9.2024, and the day the service was done decides which applies.</summary>
    [Theory]
    [InlineData("2024-08-31", 24)]
    [InlineData("2024-09-01", 25.5)]
    public void TakesTheVatRateOfTheDeliveryDate(string deliveryDate, decimal percent)
    {
        var year2024 = new FiscalYear(new(2024, 1, 1), new(2024, 12, 31));
        var draft = InvoiceDraft() with { InvoiceDate = Date("2024-09-02"), DeliveryDate = Date(deliveryDate) };

        var result = Invoice.Prepare(draft, InvoicingSettings(), year2024, VatRateTable.Finland);

        Assert.Equal(percent, result.Invoice?.Sums.VatPercent);
    }

    [Fact]
    public void RefusesAnInvoiceWithoutACustomerOrRows()
    {
        var draft = InvoiceDraft() with { CustomerName = " ", CustomerAddress = "", Rows = [] };

        Assert.Equal(
            [
                new InvoiceError(InvoiceErrorKind.MissingCustomerName),
                new InvoiceError(InvoiceErrorKind.MissingCustomerAddress),
                new InvoiceError(InvoiceErrorKind.NoRows),
            ],
            ErrorsOf(draft));
    }

    [Fact]
    public void RefusesRowsWithoutADescriptionAQuantityOrAPrice()
    {
        var draft = InvoiceDraft(
            Row(10.00m) with { Description = " " },
            Row(10.00m, quantity: 0),
            Row(-10.00m),
            Row(999_999_999_999.99m, quantity: 2));

        Assert.Equal(
            [
                new InvoiceError(InvoiceErrorKind.MissingDescription, 0),
                new InvoiceError(InvoiceErrorKind.QuantityNotPositive, 1),
                new InvoiceError(InvoiceErrorKind.PriceNotPositive, 2),
                new InvoiceError(InvoiceErrorKind.AmountTooLarge, 3),
            ],
            ErrorsOf(draft));
    }

    /// <summary>
    /// A hundred thousand times the largest price that can be typed is more than any amount, either way. Such a row is
    /// refused, and the form shows no sums for it, without anything failing on the way.
    /// </summary>
    [Theory]
    [InlineData(100_000)]
    [InlineData(-100_000)]
    public void RefusesARowWhoseAmountIsTooLargeEitherWay(decimal quantity)
    {
        var row = Row(999_999_999_999.99m, quantity);

        Assert.Contains(new InvoiceError(InvoiceErrorKind.AmountTooLarge, 0), ErrorsOf(InvoiceDraft(row)));
        Assert.Null(InvoiceSums.On(new(2026, 12, 18), [row], VatRateTable.Finland));
    }

    [Theory]
    [InlineData("2026-12-21", "2026-12-22", InvoiceErrorKind.DeliveryAfterInvoiceDate)]
    [InlineData("2027-01-08", "2027-01-05", InvoiceErrorKind.DeliveryDateOutsideFiscalYear)]
    [InlineData("2028-12-21", "2026-12-18", InvoiceErrorKind.InvoiceDateTooLate)]
    public void RefusesDatesThatCannotBeInvoicedOrBooked(string invoiceDate, string deliveryDate, InvoiceErrorKind error)
    {
        var draft = InvoiceDraft() with { InvoiceDate = Date(invoiceDate), DeliveryDate = Date(deliveryDate) };

        Assert.Equal([new InvoiceError(error)], ErrorsOf(draft));
    }

    [Fact]
    public void RefusesAnInvoiceDateWhoseDueDateIsPastTheEndOfTheCalendar()
    {
        var lastYear = new FiscalYear(new(9999, 1, 1), new(9999, 12, 31));
        var draft = InvoiceDraft() with { InvoiceDate = new(9999, 12, 30), DeliveryDate = new(9999, 12, 30) };

        var result = Invoice.Prepare(draft, InvoicingSettings(), lastYear, VatRateTable.Finland);

        Assert.Equal([new InvoiceError(InvoiceErrorKind.InvoiceDateTooLate)], result.Errors);
    }

    [Fact]
    public void RefusesADeliveryDateThatHasNoVatRate()
    {
        var year2023 = new FiscalYear(new(2023, 1, 1), new(2023, 12, 31));
        var draft = InvoiceDraft() with { InvoiceDate = Date("2023-06-02"), DeliveryDate = Date("2023-06-01") };

        var result = Invoice.Prepare(draft, InvoicingSettings(), year2023, VatRateTable.Finland);

        Assert.Equal([new InvoiceError(InvoiceErrorKind.NoVatRateForDate)], result.Errors);
    }

    [Fact]
    public void BooksTheSaleOnTheDeliveryDateAgainstTheReceivablesWithTheVatOfTheInvoice()
    {
        var invoice = Prepared(InvoiceDraft(Row(175.00m)));

        var voucher = VoucherOf(invoice);

        Assert.Equal(invoice.Draft.DeliveryDate, voucher.Date);
        Assert.Equal(
            [
                new VoucherLine(Sales, Euros(-139.44m), new VatTag(VatCode.DomesticSale, 25.5m, VatLineRole.Base)),
                new VoucherLine(OutputVat, -invoice.Sums.Vat, new VatTag(VatCode.DomesticSale, 25.5m, VatLineRole.OutputVat)),
                new VoucherLine(Receivables, invoice.Sums.Total),
            ],
            voucher.Lines);
    }

    private static IReadOnlyList<InvoiceError> ErrorsOf(InvoiceDraft draft) =>
        Invoice.Prepare(draft, InvoicingSettings(), Year2026(), VatRateTable.Finland).Errors;
}
