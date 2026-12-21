using System.Globalization;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Reports;
using Redovisaren.Core.Vat;

namespace Redovisaren.Tests;

/// <summary>
/// Made-up accounts and bookkeeping events, shared by the test projects. No real bookkeeping data
/// (CLAUDE.md rule 28).
/// </summary>
internal static class TestBooks
{
    public const string Bank = "1910";
    public const string InputVat = "1763";
    public const string OwnerLoan = "2330";
    public const string OutputVat = "2939";
    public const string Sales = "3000";
    public const string ItServices = "6800";
    public const string OfficeSupplies = "7600";
    public const string RetiredAccount = "9990";

    // Accounts of the equity, which only the tests that need them and the screenshots add to the chart.
    public const string ShareCapital = "2000";
    public const string RetainedEarnings = "2250";

    // The account of the receivables, which only the tests of invoices and the screenshots add to the chart.
    public const string Receivables = "1700";

    public static readonly VatAccounts VatBooking = new(InputVat, OutputVat);

    /// <summary>The day of the made-up events unless a test gives another: a day in the middle of 2026.</summary>
    public static readonly DateOnly EventDay = new(2026, 3, 15);

    /// <summary>The accounts, each on a line of the bokslut except the old account, which never got one.</summary>
    public static IReadOnlyList<Account> Accounts() =>
    [
        new Account(Bank, "Bankkonto", AccountType.Asset, line: StatementLine.CashAndBank),
        new Account(InputVat, "Ingående moms", AccountType.Asset, line: StatementLine.Receivables),
        new Account(OwnerLoan, "Skuld till delägare", AccountType.Liability, line: StatementLine.ShortTermLiabilities),
        new Account(OutputVat, "Utgående moms", AccountType.Liability, line: StatementLine.ShortTermLiabilities),
        new Account(Sales, "Försäljning", AccountType.Revenue, line: StatementLine.NetTurnover),
        new Account(ItServices, "IT-tjänster", AccountType.Expense, line: StatementLine.MaterialsAndServices),
        new Account(OfficeSupplies, "Kontorsmaterial", AccountType.Expense, line: StatementLine.OtherOperatingExpenses),
        new Account(RetiredAccount, "Gammalt konto", AccountType.Expense, isActive: false),
    ];

    public static ChartOfAccounts Chart() => new(Accounts());

    /// <summary>The chart with one account changed, for example made inactive or given another type.</summary>
    public static ChartOfAccounts ChartWith(Account changed) => new(Accounts().Select(a => a.Number == changed.Number ? changed : a));

    /// <summary>The account of the receivables (kundfordringar), which an invoice is booked against until it is paid.</summary>
    public static Account ReceivablesAccount() => new(Receivables, "Kundfordringar", AccountType.Asset, line: StatementLine.Receivables);

    /// <summary>The chart with the account of the receivables.</summary>
    public static ChartOfAccounts InvoicingChart() => new([.. Accounts(), ReceivablesAccount()]);

    /// <summary>
    /// The made-up company's invoicing. The IBAN is the example of the Finnish banks' account number rules and the BIC
    /// a made-up one; the contact address is in a domain kept for examples.
    /// </summary>
    public static InvoiceSettings InvoiceTerms() => new(
        "Exempelvägen 1\n22100 Mariehamn",
        "FI2112345600000785",
        "EXMPFIHH",
        PaymentTermDays: 14,
        Sales,
        Receivables,
        FirstNumber: 1,
        "info@exempelbolaget.example");

    /// <summary>The settings with the invoicing filled in.</summary>
    public static CompanySettings InvoicingSettings() => Settings() with { Invoicing = InvoiceTerms() };

    /// <summary>
    /// A made-up invoice to a company, made on 21.12.2026 for a service done three days earlier, with the rows given or
    /// else one row of IT support for 175,00 € with VAT.
    /// </summary>
    public static InvoiceDraft InvoiceDraft(params InvoiceRow[] rows) => new(
        new(2026, 12, 21),
        new(2026, 12, 18),
        "Kunden Ab",
        "Kundgatan 2\n00100 Helsingfors",
        rows.Length > 0 ? rows : [Row(175.00m)],
        Note: null);

    /// <summary>A row of IT support at a price with VAT, once unless a quantity is given.</summary>
    public static InvoiceRow Row(decimal euros, decimal quantity = 1) => new("IT-support", quantity, Euros(euros));

    public static CompanySettings Settings() => new(
        "Exempelbolaget Ab",
        "1234567-8",
        VatBooking,
        [new PaymentMethod("Bolagets bankkonto", Bank), new PaymentMethod("Betalt privat", OwnerLoan)],
        Templates: []);

    /// <summary>A date written as in ISO 8601 ("2026-03-15"), which reads more easily in a test than three numbers.</summary>
    public static DateOnly Date(string isoDate) => DateOnly.Parse(isoDate, CultureInfo.InvariantCulture);

    public static FiscalYear Year2026(bool locked = false) => new(new(2026, 1, 1), new(2026, 12, 31), locked);

    /// <summary>The days of a report in 2026, from one date to another, written as in ISO 8601.</summary>
    public static ReportPeriod Period(string start, string end) => new(Year2026(), Date(start), Date(end));

    public static Ledger NewLedger() => new(Year2026(), Chart());

    public static Money Euros(decimal euros) => Money.FromEuros(euros);

    public static VoucherLine Line(string account, decimal euros) => new(account, Euros(euros));

    /// <summary>Opening balances, in euros per account.</summary>
    public static Dictionary<string, Money> Balances(params (string Account, decimal Euros)[] lines) =>
        lines.ToDictionary(l => l.Account, l => Euros(l.Euros));

    /// <summary>A balanced voucher without VAT: something bought for the given amount with the owner's money.</summary>
    /// <param name="account">The account of the cost: office supplies unless another is given.</param>
    public static VoucherDraft Purchase(
        decimal euros, DateOnly? date = null, string description = "Kontorsmaterial", string account = OfficeSupplies) =>
        new(date ?? EventDay, description,
        [
            Line(account, euros),
            Line(OwnerLoan, -euros),
        ]);

    /// <summary>A voucher that does not balance: 1,00 € in debit and 0,99 € in credit.</summary>
    public static VoucherDraft Unbalanced() => new(new(2026, 3, 1), "Obalans", [Line(OfficeSupplies, 1.00m), Line(OwnerLoan, -0.99m)]);

    /// <summary>A balanced voucher without VAT: a sale for the given amount, paid to the bank account.</summary>
    public static VoucherDraft Sale(decimal euros, DateOnly? date = null) =>
        new(date ?? EventDay, "Försäljning",
        [
            Line(Bank, euros),
            Line(Sales, -euros),
        ]);

    /// <summary>Office supplies bought with the owner's own money, as the owner describes it.</summary>
    public static SimpleEntry PurchaseEntry(
        decimal euros,
        VatCode code = VatCode.DomesticPurchase,
        VatRateKind kind = VatRateKind.General,
        DateOnly? date = null) =>
        new(date ?? EventDay, "Kontorsmaterial", Euros(euros), OfficeSupplies, OwnerLoan, code, kind);

    /// <summary>
    /// An IT service bought from abroad with the owner's own money, as the owner describes it: the buyer owes the VAT and
    /// may deduct it.
    /// </summary>
    public static SimpleEntry ServiceEntry(decimal euros) => PurchaseEntry(euros, VatCode.ForeignServicePurchase) with { AccountNumber = ItServices };

    /// <summary>A sale paid to the bank account, as the owner describes it, with VAT included in the amount.</summary>
    public static SimpleEntry SaleEntry(decimal euros, VatRateKind kind = VatRateKind.General, DateOnly? date = null) =>
        new(date ?? EventDay, "Försäljning", Euros(euros), Sales, Bank, VatCode.DomesticSale, kind);

    /// <summary>
    /// A template for a made-up service that comes back every month: bought from abroad and paid with the owner's own
    /// money, with an amount only if one is given.
    /// </summary>
    public static EntryTemplate ServiceTemplate(string name, decimal? euros = null) =>
        new(name, ItServices, OwnerLoan, VatCode.ForeignServicePurchase, VatRateKind.General, euros is { } amount ? Euros(amount) : null);
}
