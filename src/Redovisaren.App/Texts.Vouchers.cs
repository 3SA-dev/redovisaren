using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Storage;

namespace Redovisaren.App;

// What belongs to vouchers: templates, the sums of debit and credit, and documents.
public static partial class Texts
{
    /// <summary>
    /// What a template fills in besides its name, as in "6800 IT-tjänster · Ingen moms · Betalt privat · 20,00 €". The
    /// payment method is named by the account it went through when none goes through that account any longer.
    /// </summary>
    public static string TemplateSummary(EntryTemplate template, ChartOfAccounts chart, CompanySettings settings) => Format(
        Strings.TemplateSummary,
        Account(chart, template.AccountNumber),
        VatChoice(template.VatCode, template.RateKind, percent: null),
        settings.PaymentMethodOf(template)?.Name ?? Account(chart, template.CounterAccountNumber),
        template.Amount is { } amount ? Euros(amount) : Strings.TemplateWithoutAmount);

    /// <summary>A sentence that says whether the debit and the credit column add up to the same, or how much they differ.</summary>
    public static string Difference(DebitCreditTotals totals) =>
        !totals.AllRead ? Strings.DifferenceUnknown
        : totals.Difference.IsZero ? Strings.DebitEqualsCredit
        : totals.Difference.IsPositive ? Format(Strings.DebitExceedsCredit, totals.Difference)
        : Format(Strings.CreditExceedsDebit, totals.Difference.Negate());

    /// <summary>
    /// Which other vouchers of the fiscal year a document belongs to, as in "Hör också till verifikat 3, 7.", or null
    /// when it belongs to no other.
    /// </summary>
    /// <param name="vouchers">The vouchers the document belongs to.</param>
    /// <param name="year">The fiscal year on the page.</param>
    /// <param name="except">The voucher on the page, which is not mentioned.</param>
    public static string? AlsoBelongsTo(IEnumerable<VoucherReference> vouchers, FiscalYear year, int? except = null) =>
        NumberSentence(Strings.DocumentAlsoBelongsTo, NumbersIn(vouchers, year).Where(number => number != except));

    /// <summary>
    /// Why a file was not added to the inbox although the bookkeeping file has exactly the same document: it waits in the
    /// inbox already, or it belongs to a voucher, as in "Filen är redan underlag till verifikat 3.".
    /// </summary>
    /// <param name="document">The document that the bookkeeping file has, maybe under another name.</param>
    /// <param name="year">The fiscal year that vouchers are booked in.</param>
    public static string AlreadyStored(AttachmentInfo document, FiscalYear year) =>
        document.IsInInbox
            ? Strings.InboxAlreadyThere
            : NumberSentence(Strings.InboxAlreadyBooked, NumbersIn(document.Vouchers, year)) ?? Strings.InboxBookedInAnotherYear;

    /// <summary>The numbers of those of the vouchers that are booked in a fiscal year.</summary>
    private static IEnumerable<int> NumbersIn(IEnumerable<VoucherReference> vouchers, FiscalYear year) =>
        vouchers.Where(voucher => voucher.FiscalYearStart == year.Start).Select(voucher => voucher.Number);
}
