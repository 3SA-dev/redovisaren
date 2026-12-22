using System.Globalization;
using Redovisaren.App;
using Redovisaren.App.ViewModels;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Screenshots;

// What the owner does in the program: filling in forms, choosing in lists and pressing buttons.
internal static partial class Program
{
    /// <summary>Fills in the form for a new file with a mistake of each kind, so that every error shows.</summary>
    private static void TypeMistakes(NewFileViewModel form)
    {
        form.YearStart = "1.1.2026";
        form.YearEnd = "31.12.2027";
        form.Bank.Form.Number = "19x0";
        form.OwnerLoan.Form.Number = InputVat;
        form.InputVat.Form.Number = InputVat;
        form.OutputVat.Form.Name = "";
    }

    /// <summary>Fills in the form for a new file with the made-up company, keeping the program's account names.</summary>
    private static void Fill(NewFileViewModel form)
    {
        var settings = Settings();
        form.Company.Name = settings.CompanyName;
        form.Company.BusinessId = settings.BusinessId ?? "";
        form.YearStart = DateText.Format(Year2026().Start);
        form.YearEnd = DateText.Format(Year2026().End);
        form.Bank.Form.Number = Bank;
        form.OwnerLoan.Form.Number = OwnerLoan;
        form.InputVat.Form.Number = InputVat;
        form.OutputVat.Form.Number = OutputVat;
    }

    /// <summary>
    /// Fills in the invoicing with a mistake of each kind that the form lets through, so that every error shows: an
    /// FO-nummer without its hyphen, no address, a mistyped IBAN, a BIC that is too short, a term with a word in it and a
    /// first number of 0. An account of the wrong type cannot be chosen, since the lists offer only the accounts that fit.
    /// Only the account of the sales is chosen, since the chart has none for the receivables yet.
    /// </summary>
    private static void TypeInvoicingMistakes(SettingsViewModel settings)
    {
        settings.Company.BusinessId = "12345678";
        var invoicing = settings.Invoicing;
        invoicing.Iban = "FI21 1234 5600 0007 86";
        invoicing.Bic = "EXMP";
        invoicing.PaymentTermDays = "14 dagar";
        invoicing.SalesAccount = ChosenAccount(invoicing.SalesAccountChoices, InvoiceTerms().SalesAccountNumber);
        invoicing.FirstNumber = "0";
    }

    /// <summary>Fills in the invoicing with the made-up company's, the way the owner would, with the IBAN in groups as a bank shows it.</summary>
    private static void FillInvoicing(SettingsViewModel settings)
    {
        var terms = InvoiceTerms();
        settings.Company.BusinessId = Settings().BusinessId ?? "";
        var invoicing = settings.Invoicing;
        invoicing.Address = terms.Address;
        invoicing.Iban = BankAccounts.FormatIban(terms.Iban);
        invoicing.Bic = terms.Bic ?? "";
        invoicing.PaymentTermDays = terms.PaymentTermDays.ToString(CultureInfo.InvariantCulture);
        ChooseInvoicingAccounts(invoicing, terms);
        invoicing.FirstNumber = terms.FirstNumber.ToString(CultureInfo.InvariantCulture);
        invoicing.Contact = terms.Contact ?? "";
    }

    /// <summary>Chooses the accounts of the invoicing, the way the owner would in the lists.</summary>
    private static void ChooseInvoicingAccounts(InvoicingForm invoicing, InvoiceSettings terms)
    {
        invoicing.SalesAccount = ChosenAccount(invoicing.SalesAccountChoices, terms.SalesAccountNumber);
        invoicing.ReceivablesAccount = ChosenAccount(invoicing.ReceivablesAccountChoices, terms.ReceivablesAccountNumber);
    }

    /// <summary>Adds an account the way the owner would, with the form for a new account.</summary>
    private static void Add(ChartViewModel chart, Account account)
    {
        chart.NewAccount.Number = account.Number;
        chart.NewAccount.Name = account.Name;
        chart.NewAccount.Type = account.Type;
        chart.NewAccount.Line = account.Line;
        chart.AddCommand.Execute(null);
    }

    /// <summary>
    /// Fills in the Kvitto tab the way the owner would: paid with the owner's own money, unless the account of another
    /// payment method is given.
    /// </summary>
    private static void TypeReceipt(
        ReceiptFields receipt, string amount, VatChoice? vat, string? account, string paymentAccount = OwnerLoan)
    {
        receipt.Amount = amount;
        receipt.Vat = vat;
        receipt.AccountNumber = account is null ? null : ChosenAccount(receipt.Accounts, account);
        receipt.PaymentMethod = receipt.PaymentMethods.Single(method => method.AccountNumber == paymentAccount);
    }

    /// <summary>A VAT code at the general rate, as the owner would choose it in the list.</summary>
    private static VatChoice GeneralRate(ReceiptFields receipt, VatCode code) =>
        receipt.VatChoices.Single(choice => choice.Code == code && choice.Kind == VatRateKind.General);

    /// <summary>Fills in a row on the Fri tab the way the owner would.</summary>
    private static void TypeLine(FreeLineRow row, string account, string debit, string credit)
    {
        row.AccountNumber = ChosenAccount(row.Accounts, account);
        row.Debit = debit;
        row.Credit = credit;
    }

    /// <summary>
    /// An account chosen the way the owner chooses it: in the list that the form offers. An account that is not in the
    /// list stops the tool here.
    /// </summary>
    private static string ChosenAccount(IReadOnlyList<Choice<string>> choices, string number) =>
        choices.SingleOrDefault(choice => choice.Value == number)?.Value
        ?? throw new InvalidOperationException($"The form offers no account {number}.");

    /// <summary>The row of a statement that the step chooses, the way the owner would choose it in the list.</summary>
    private static StatementRow StatementRowOf(StatementViewModel statement, Func<StatementRow, bool> isWanted) =>
        statement.Rows.OfType<StatementRow>().SingleOrDefault(isWanted)
        ?? throw new InvalidOperationException($"{statement.Title} has no such row.");

    /// <summary>Types an opening balance in the row of an account, the way the owner would.</summary>
    private static void Type(OpeningBalancesViewModel page, string account, string debit, string credit)
    {
        var row = page.Rows.Single(row => row.Number == account);
        row.Debit = debit;
        row.Credit = credit;
    }

    /// <summary>The page the program shows now.</summary>
    private static TPage PageOf<TPage>(MainViewModel main)
        where TPage : class => Expect<TPage>(main.Page);

    /// <summary>Chooses a part of the books on the left, the way the owner would, and returns its page.</summary>
    private static TPage Choose<TPage>(BooksViewModel books, string name)
        where TPage : class
    {
        books.SelectedSection = books.Sections.Single(section => section.Name == name);
        return Expect<TPage>(books.Section);
    }

    /// <summary>
    /// Chooses another part of the books while the page has changes that are not saved, and stays when the program asks,
    /// the way the owner would. Stops the tool unless the program asks about the page and keeps it.
    /// </summary>
    private static void ChooseAnotherPartButStay(BooksViewModel books, ScriptedQuestion question)
    {
        var shown = books.SelectedSection;
        var page = books.Section;
        question.Answer(goOn: false, shown.Name, Leaving.OtherPart, () => books.SelectedSection = books.Sections.First(section => section != shown));
        if (books.SelectedSection != shown || books.Section != page)
        {
            throw new InvalidOperationException($"The page under {shown.Name} went away although the owner chose to stay.");
        }
    }

    /// <summary>
    /// Books what the form holds, the way the owner would, and stops the tool if it is refused (see
    /// <see cref="ExpectSaved"/>). The message also has the error under the receipt's lines if there is one, such as a
    /// VAT code that does not fit the account.
    /// </summary>
    private static void Book(VoucherForm voucher)
    {
        voucher.SaveCommand.Execute(null);
        ExpectSaved(voucher.Problem is { } problem ? $"{problem} {voucher.Receipt.LinesError}" : null, "The voucher");
    }

    /// <summary>
    /// Stops the tool if what the step just did was refused, with the sentence that the page shows, rather than at a
    /// later step that cannot find what it needs, or after screenshots that show other amounts.
    /// </summary>
    /// <param name="problem">The sentence that the page shows when it refuses, or null.</param>
    /// <param name="what">What the step did, for the message.</param>
    private static void ExpectSaved(string? problem, string what)
    {
        if (problem is not null)
        {
            throw new InvalidOperationException($"{what} was refused: {problem}");
        }
    }

    /// <summary>
    /// Stops the tool unless what the step just did was refused with a sentence that says so, so that a screenshot of
    /// the errors never shows a form that the program took instead.
    /// </summary>
    /// <param name="problem">The sentence that the page shows when it refuses, or null.</param>
    /// <param name="what">What the step tried, for the message.</param>
    private static void ExpectRefused(string? problem, string what)
    {
        if (problem is null)
        {
            throw new InvalidOperationException($"{what} was not refused, but the step expects it to be.");
        }
    }

    /// <summary>Stops the tool unless a list has the account chosen, such as one that the step just added from under it.</summary>
    /// <param name="chosen">The number of the account chosen in the list, or null.</param>
    /// <param name="number">The account that the step expects.</param>
    /// <param name="what">What the account is, for the message.</param>
    private static void ExpectChosen(string? chosen, string number, string what)
    {
        if (chosen != number)
        {
            throw new InvalidOperationException($"{what} is not chosen in its list, which has {chosen ?? "nothing"} chosen.");
        }
    }

    /// <summary>A page, or a panel on a page, which the step expects to be a <typeparamref name="TPage"/>.</summary>
    private static TPage Expect<TPage>(object page)
        where TPage : class =>
        page as TPage
        ?? throw new InvalidOperationException($"Expected {typeof(TPage).Name}, but the program shows {page.GetType().Name}.");
}
