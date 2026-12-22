using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;

namespace Redovisaren.Core.Invoicing;

/// <summary>
/// What the invoices need besides the company's name and FO-nummer, which are in <see cref="CompanySettings"/>: the
/// company's address, where and when the customers pay, and the accounts that an invoice is booked on.
/// </summary>
/// <param name="Address">The company's address on the invoices, one line per row.</param>
/// <param name="Iban">The account that the customers pay to, as <see cref="BankAccounts.Normalize"/> writes it.</param>
/// <param name="Bic">The bank's BIC, as <see cref="BankAccounts.Normalize"/> writes it, or null to leave it out.</param>
/// <param name="PaymentTermDays">The days from the invoice date to the due date.</param>
/// <param name="SalesAccountNumber">The revenue account that the sales are booked on.</param>
/// <param name="ReceivablesAccountNumber">
/// The account of the receivables (kundfordringar), where an invoice stays until the customer pays it.
/// </param>
/// <param name="FirstNumber">The number of the first invoice. Each later invoice gets the number after the newest.</param>
/// <param name="Contact">An e-mail address or a phone number for the invoices, or null for none.</param>
public sealed record InvoiceSettings(
    string Address,
    string Iban,
    string? Bic,
    int PaymentTermDays,
    string SalesAccountNumber,
    string ReceivablesAccountNumber,
    int FirstNumber,
    string? Contact)
{
    /// <summary>The longest payment term, in days. A longer one is more likely a typing error than a real term.</summary>
    public const int MaxPaymentTermDays = 365;

    /// <summary>
    /// The largest first number: nine digits, which leaves room for more than a billion invoices after it before the
    /// numbers no longer fit in an <see cref="int"/>.
    /// </summary>
    public const int MaxFirstNumber = 999_999_999;

    /// <summary>
    /// The type and the line of the bokslut that an account for the sales gets when the owner adds it from the settings
    /// of the invoicing: a revenue on Omsättning, where the sales of the company's services are shown (docs/regler.md,
    /// Bokslut för mikroföretag). The owner can move it to another line under Kontoplan.
    /// </summary>
    public static (AccountType Type, StatementLine Line) NewSalesAccount { get; } = (AccountType.Revenue, StatementLine.NetTurnover);

    /// <summary>As <see cref="NewSalesAccount"/> for the receivables: an asset on Fordringar, among the current assets.</summary>
    public static (AccountType Type, StatementLine Line) NewReceivablesAccount { get; } = (AccountType.Asset, StatementLine.Receivables);

    /// <summary>
    /// The accounts of a chart that the settings accept for the sales, so that a list made from them offers no account
    /// that saving would refuse.
    /// </summary>
    public static IEnumerable<Account> SalesAccountsIn(ChartOfAccounts chart) =>
        chart.ActiveAccounts.Where(account => FitsSales(account.Type));

    /// <summary>The accounts of a chart that the settings accept for the receivables, as <see cref="SalesAccountsIn"/>.</summary>
    public static IEnumerable<Account> ReceivablesAccountsIn(ChartOfAccounts chart) =>
        chart.ActiveAccounts.Where(account => FitsReceivables(account.Type));

    /// <summary>
    /// Whether the sales can be booked on an account of a type: one that takes the VAT code of the invoice's voucher, as a
    /// sale on the receipt form does.
    /// </summary>
    internal static bool FitsSales(AccountType type) => EntryVat.Fits(Invoice.SaleVatCode, type);

    /// <summary>Whether an account of a type can hold the receivables, which are money that the customers owe the company.</summary>
    internal static bool FitsReceivables(AccountType type) => type == AccountType.Asset;
}
