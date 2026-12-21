using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Tests;

/// <summary>Builds and books vouchers for a test, and fails the test with the reason when the program refuses one.</summary>
internal static class Booking
{
    /// <summary>The voucher that the receipt form makes of an entry.</summary>
    /// <param name="entry">The entry, as the owner describes it.</param>
    /// <param name="accounts">The VAT accounts in the settings, or null for the usual ones.</param>
    /// <param name="chart">The chart of accounts, or null for the usual one.</param>
    public static VoucherDraft Build(SimpleEntry entry, VatAccounts? accounts = null, ChartOfAccounts? chart = null)
    {
        var result = SimpleEntryBuilder.Build(entry, chart ?? Chart(), accounts ?? VatBooking, VatRateTable.Finland);
        Assert.True(result.Succeeded, $"Expected a voucher but got {result.Error}.");
        return result.Draft!;
    }

    public static Voucher BookOrFail(Ledger ledger, VoucherDraft draft) => Booked(ledger.Book(draft));

    /// <summary>An invoice of the made-up company in 2026, checked and with its sums.</summary>
    /// <param name="draft">The invoice as the owner filled it in.</param>
    /// <param name="seller">The company's settings, or null for the made-up company's.</param>
    public static Invoice Prepared(InvoiceDraft draft, CompanySettings? seller = null)
    {
        var result = Invoice.Prepare(draft, seller ?? InvoicingSettings(), Year2026(), VatRateTable.Finland);
        Assert.True(result.Succeeded, $"The invoice was refused: {string.Join(", ", result.Errors.Select(e => e.Kind))}.");
        return result.Invoice!;
    }

    /// <summary>The voucher of an invoice, as it is booked with the chart that has the account of the receivables.</summary>
    public static VoucherDraft VoucherOf(Invoice invoice, string description = "Faktura 1, Kunden Ab")
    {
        var result = invoice.Voucher(description, InvoicingChart());
        Assert.True(result.Succeeded, $"Expected a voucher but got {result.Error}.");
        return result.Draft!;
    }

    /// <summary>Books the correction of a voucher, dated <paramref name="date"/>.</summary>
    public static Voucher CorrectOrFail(Ledger ledger, int number, DateOnly date) =>
        Booked(ledger.BookCorrection(number, date, $"Rättelse av verifikat {number}"));

    /// <summary>The voucher of a booking, from the books or from the file.</summary>
    public static Voucher Booked(BookingResult result)
    {
        Assert.True(result.Succeeded, $"Booking was refused: {string.Join(", ", result.Errors.Select(e => e.Kind))}.");
        return result.Voucher!;
    }

    /// <summary>A voucher as the file holds it, made from a draft without the checks of booking.</summary>
    public static Voucher Restored(int number, VoucherDraft draft, int? corrects = null) =>
        Voucher.Restore(number, draft.Date, draft.Description, draft.Lines, corrects);

    /// <summary>The voucher, and the rule it breaks, for which books of 2026 with these vouchers cannot be opened.</summary>
    public static (int? VoucherNumber, VoucherErrorKind? Rule) RefusalOf(params Voucher[] vouchers)
    {
        var error = Assert.Throws<InvalidBooksException>(() => new Ledger(Year2026(), Chart(), vouchers));
        return (error.VoucherNumber, error.VoucherError?.Kind);
    }
}
