using System.Text;
using Redovisaren.Core.Accounting;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class InvoiceTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void KeepsTheSettingsForInvoices()
    {
        var path = CreateAndClose(_folder, file => SetUpInvoicing(file));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(InvoiceTerms(), reopened.Settings().Invoicing);
    }

    [Fact]
    public void MakesTheInvoiceItsVoucherAndItsPdfTogether()
    {
        using var file = InvoicingFile();
        var invoice = Prepared(InvoiceDraft());
        var pdf = MadeUpPdf(1);

        var voucher = Booked(file.CreateInvoice(Year2026(), 1, invoice, VoucherOf(invoice), "Faktura 1.pdf", pdf));

        var made = Assert.Single(file.Invoices());
        Assert.Equal(
            new InvoiceInfo(
                1,
                Date("2026-12-21"),
                Date("2026-12-18"),
                Date("2027-01-04"),
                "Kunden Ab",
                "Kundgatan 2\n00100 Helsingfors",
                Euros(175.00m),
                new VoucherReference(Year2026().Start, voucher.Number),
                made.DocumentId),
            made);
        Assert.Equal(pdf, file.ReadDocument(made.DocumentId));
        Assert.Equal([made.DocumentId], file.DocumentsOf(Year2026(), voucher.Number).Select(document => document.Id));
        Assert.Equal(Euros(175.00m), file.Ledger(Year2026()).Balance(Receivables));
    }

    [Fact]
    public void NumbersTheInvoicesWithoutGapsFromTheFirstNumber()
    {
        using var file = InvoicingFile(firstNumber: 7);

        Assert.Null(file.NewestInvoiceNumber());
        Assert.Equal(7, file.NextInvoiceNumber());
        Create(file, 7);
        Assert.Equal(7, file.NewestInvoiceNumber());
        Assert.Equal(8, file.NextInvoiceNumber());
        Assert.Throws<ArgumentException>(() => Create(file, 9));

        Assert.Equal([7], file.Invoices().Select(invoice => invoice.Number));
    }

    [Fact]
    public void WritesNothingWhenTheVoucherIsRefused()
    {
        using var file = InvoicingFile();
        file.LockFiscalYear(Year2026());
        var invoice = Prepared(InvoiceDraft());

        var result = file.CreateInvoice(Year2026(), 1, invoice, VoucherOf(invoice), "Faktura 1.pdf", MadeUpPdf(1));

        Assert.Equal([VoucherErrorKind.FiscalYearLocked], result.Errors.Select(error => error.Kind));
        Assert.Empty(file.Invoices());
        Assert.Empty(file.Inbox());
        Assert.Equal(1, file.NextInvoiceNumber());
    }

    [Fact]
    public void TheFileRefusesToChangeOrRemoveAMadeInvoiceOrToLeaveAGapInTheNumbers()
    {
        var path = CreateAndClose(_folder, file =>
        {
            SetUpInvoicing(file);
            Create(file, 1);
        });
        using var raw = RawConnection(path);

        AssertFileRefuses(raw, "UPDATE invoice SET total_cents = 100", "A made invoice cannot be changed.");
        AssertFileRefuses(raw, "DELETE FROM invoice", "A made invoice cannot be removed.");
        AssertFileRefuses(
            raw,
            "INSERT INTO invoice VALUES (3, '2026-12-21', '2026-12-18', '2027-01-04', 'Kunden Ab', 'Kundgatan 2', 100, 1, 9, 1)",
            "Invoice numbers must run without gaps from the first number.");
    }

    /// <summary>Gives the made-up company the account of the receivables and its settings for invoices.</summary>
    private static void SetUpInvoicing(BookkeepingFile file, int firstNumber = 1)
    {
        file.AddAccount(ReceivablesAccount());
        Assert.Empty(file.UpdateSettings(InvoicingSettings() with { Invoicing = InvoiceTerms() with { FirstNumber = firstNumber } }));
    }

    private BookkeepingFile InvoicingFile(int firstNumber = 1)
    {
        var file = CreateFile(_folder);
        SetUpInvoicing(file, firstNumber);
        return file;
    }

    /// <summary>Makes the made-up invoice with a number, and fails the test if the file refuses it.</summary>
    private static Voucher Create(BookkeepingFile file, int number)
    {
        var invoice = Prepared(InvoiceDraft());
        var voucher = VoucherOf(invoice, $"Faktura {number}, Kunden Ab");
        return Booked(file.CreateInvoice(Year2026(), number, invoice, voucher, $"Faktura {number}.pdf", MadeUpPdf(number)));
    }

    /// <summary>
    /// A made-up PDF file of an invoice. Only its type and size are checked, so a few bytes do, and its number makes the
    /// file of each invoice a document of its own.
    /// </summary>
    private static byte[] MadeUpPdf(int number) => Encoding.ASCII.GetBytes($"%PDF-1.4\n% Faktura {number}\n%%EOF\n");
}
