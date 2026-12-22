using System.IO;
using Redovisaren.App;
using Redovisaren.App.Resources;
using Redovisaren.App.ViewModels;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Core.Vat;
using Redovisaren.Storage;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Screenshots;

/// <summary>
/// Usage: Redovisaren.Screenshots [output folder]. Goes through the program the way the owner
/// would, with the made-up company of the tests, and writes a PNG of the window after each step.
/// No window is shown on screen, and the bookkeeping file is made in a temporary folder.
/// </summary>
internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var output = args.Length > 0 ? args[0] : "screenshots";
        Directory.CreateDirectory(output);

        // The program's own App, so that the pages get the same resources and styles as when
        // the program runs. It is never started, so no window opens.
        var app = new Redovisaren.App.App();
        app.InitializeComponent();

        var folder = Directory.CreateTempSubdirectory("redovisaren-screenshots-");
        try
        {
            var dialogs = new FixedFileDialogs(Path.Combine(folder.FullName, Settings().CompanyName + BookkeepingFile.Extension), output);
            var question = new ScriptedQuestion();
            using var main = new MainViewModel(dialogs, question, RememberedPaths.In(folder.FullName));
            TakeScreenshots(main, dialogs, question, new Shots(main, output));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        return 0;
    }

    /// <summary>Goes through the program part by part, in the order that the owner would.</summary>
    /// <remarks>
    /// A question about changes that are not saved stops the tool unless a step expects it (see
    /// <see cref="ScriptedQuestion"/>), so each page that is left here without one is also checked to have nothing unsaved.
    /// </remarks>
    private static void TakeScreenshots(MainViewModel main, FixedFileDialogs dialogs, ScriptedQuestion question, Shots shots)
    {
        var books = CreateFile(main, shots);
        AddAccounts(books, shots);
        TypeOpeningBalances(books, question, shots);
        BookVouchers(books, dialogs, shots);
        ShowJournalAndGeneralLedger(books, shots);
        BookWithATemplate(books, dialogs, shots);
        ShowVatReport(books, shots);
        ShowStatements(books, question, shots);
        SetUpInvoicing(books, shots);
        MakeAnInvoice(books, shots);
        AddDocumentsToTheInbox(books, dialogs, question, shots);
        BackUpAndRestore(main, books, question, shots);
    }

    /// <summary>The start page, and the form for a new file: first with a mistake of each kind, and then filled in.</summary>
    private static BooksViewModel CreateFile(MainViewModel main, Shots shots)
    {
        shots.Take("start");

        PageOf<StartViewModel>(main).NewFileCommand.Execute(null);
        var mistakes = PageOf<NewFileViewModel>(main);
        TypeMistakes(mistakes);
        mistakes.SaveCommand.Execute(null);
        ExpectRefused(mistakes.Problem, "A new file with a mistake of each kind");
        shots.Take("new-file-errors", wholePage: true);

        mistakes.CancelCommand.Execute(null);
        PageOf<StartViewModel>(main).NewFileCommand.Execute(null);
        var form = PageOf<NewFileViewModel>(main);
        Fill(form);
        shots.Take("new-file", wholePage: true);

        form.SaveCommand.Execute(null);
        ExpectSaved(form.Problem, "The new file");
        return PageOf<BooksViewModel>(main);
    }

    /// <summary>The chart of accounts of the made-up company.</summary>
    private static void AddAccounts(BooksViewModel books, Shots shots)
    {
        var chart = Choose<ChartViewModel>(books, Strings.ChartOfAccounts);

        // The accounts that the vouchers below use, besides the four that every new file starts with.
        foreach (var number in new[] { Sales, ItServices, OfficeSupplies })
        {
            Add(chart, Accounts().Single(account => account.Number == number));
        }

        // Made-up long names. The first fits on its row. The second has to wrap, both in the list and in the
        // form for the chosen account, so it is chosen after it is added. The line of the retained earnings has a
        // long name too. The debt to the owner has no line yet, as in every new file.
        Add(chart, new(RetainedEarnings, "Vinst/förlust från tidigare perioder", AccountType.Equity, line: StatementLine.RetainedEarnings));
        Add(chart, new(
            "2620",
            "Utgående moms på tjänster köpta från länder utanför EU (omvänd momsskyldighet)",
            AccountType.Liability,
            line: StatementLine.ShortTermLiabilities));
        chart.Selected = chart.Accounts.Single(row => row.Number == "2620");
        shots.Take("chart-of-accounts");
    }

    /// <summary>The opening balances of the made-up company.</summary>
    private static void TypeOpeningBalances(BooksViewModel books, ScriptedQuestion question, Shots shots)
    {
        // Made-up opening balances: first with a mistake of each kind, then with two digits swapped, and then right.
        var balances = Choose<OpeningBalancesViewModel>(books, Strings.OpeningBalances);
        Type(balances, Bank, "2 400,00", "100");
        Type(balances, RetainedEarnings, "", "-815,20");
        Type(balances, OwnerLoan, "", "3.000,00");
        Type(balances, OutputVat, "", "215,20");
        balances.SaveCommand.Execute(null);
        ExpectRefused(balances.Problem, "Opening balances with a mistake of each kind");
        shots.Take("opening-balances-errors", wholePage: true);

        Type(balances, Bank, "2 400,00", "");
        Type(balances, RetainedEarnings, "851,20", "");
        Type(balances, OwnerLoan, "", "3000");
        balances.SaveCommand.Execute(null);
        ExpectRefused(balances.Problem, "Opening balances that do not balance");
        shots.Take("opening-balances-unbalanced", wholePage: true);

        // The balances are not saved, so choosing another part asks first.
        ChooseAnotherPartButStay(books, question);

        Type(balances, RetainedEarnings, "815,20", "");
        balances.SaveCommand.Execute(null);
        ExpectSaved(balances.Problem, "The opening balances");
        shots.Take("opening-balances", wholePage: true);
    }

    /// <summary>Receipts, a voucher on the Fri tab, errors, a correction and a sale.</summary>
    private static void BookVouchers(BooksViewModel books, FixedFileDialogs dialogs, Shots shots)
    {
        // A made-up receipt with the receipt attached as a PDF. The date is typed, since the form starts with today's
        // date only while today is in the fiscal year.
        var vouchers = Choose<VouchersViewModel>(books, Strings.Vouchers);
        var voucher = Expect<VoucherForm>(vouchers.Panel);
        voucher.Header.Date = "15.3.2026";
        voucher.Header.Description = "Kontorsmaterial";
        TypeReceipt(voucher.Receipt, "12,40", GeneralRate(voucher.Receipt, VatCode.DomesticPurchase), OfficeSupplies);
        voucher.Documents.AttachCommand.Execute(null);
        shots.Take("receipt", wholePage: true);

        // After the booking the form waits for the next voucher. Made-up lines on the Fri tab, with a digit too few.
        Book(voucher);
        voucher.IsFreeTab = true;
        voucher.Header.Description = "Webbhotell för ett år";
        TypeLine(voucher.Free.Rows[0], ItServices, "120,00", "");
        TypeLine(voucher.Free.Rows[1], Bank, "", "12,00");
        shots.Take("free-unbalanced", wholePage: true);

        // Another receipt, with a date that does not exist, an amount with a letter in it and no VAT code or account.
        voucher.IsFreeTab = false;
        voucher.Header.Date = "31.2.2026";
        voucher.Header.Description = "Kontorsmaterial";
        TypeReceipt(voucher.Receipt, "12,4o", vat: null, account: null);
        voucher.SaveCommand.Execute(null);
        ExpectRefused(voucher.Problem, "A receipt with a date that does not exist");
        shots.Take("voucher-errors", wholePage: true);

        // The booked receipt, chosen in the list, and its correction.
        vouchers.Selected = vouchers.Rows.Single(row => row.Number == 1);
        shots.Take("voucher", wholePage: true);

        Expect<VoucherDetails>(vouchers.Panel).CorrectCommand.Execute(null);
        shots.Take("correction", wholePage: true);

        // The panel shows the correction once it is booked, and the sale below gets number 3 only if it is.
        Expect<CorrectionForm>(vouchers.Panel).SaveCommand.Execute(null);
        Expect<VoucherDetails>(vouchers.Panel);
        shots.Take("correction-booked", wholePage: true);

        // A made-up sale paid to the bank account, dated before the receipt, so that the dagbok shows it first.
        dialogs.DocumentName = "faktura-it-tjanster.pdf";
        vouchers.NewCommand.Execute(null);
        voucher.Header.Date = "2.3.2026";
        voucher.Header.Description = "Försäljning av IT-tjänster";
        TypeReceipt(voucher.Receipt, "251,00", GeneralRate(voucher.Receipt, VatCode.DomesticSale), Sales, paymentAccount: Bank);
        voucher.Documents.AttachCommand.Execute(null);
        Book(voucher);
    }

    /// <summary>The dagbok, the huvudbok with a wrong period first, and a voucher opened from the huvudbok.</summary>
    private static void ShowJournalAndGeneralLedger(BooksViewModel books, Shots shots)
    {
        Choose<JournalViewModel>(books, Strings.Journal);
        shots.Take("journal", wholePage: true);

        // The huvudbok for March, after an end date outside the fiscal year was typed first.
        var ledger = Choose<GeneralLedgerViewModel>(books, Strings.GeneralLedger);
        ledger.Period.From = "1.3.2026";
        ledger.Period.To = "31.3.2027";
        ledger.Period.ShowCommand.Execute(null);
        ExpectRefused(ledger.Period.Error, "A period that ends after the fiscal year");
        shots.Take("period-error");

        ledger.Period.To = "31.3.2026";
        ledger.Period.ShowCommand.Execute(null);
        shots.Take("general-ledger", wholePage: true);

        // Enter on the sale's first row, which is on the bank account, opens the sale on the vouchers page. The list
        // gives the command its chosen row.
        ledger.Selected = ledger.Rows.OfType<LedgerRow>().First(row => row.VoucherNumber == 3);
        ledger.OpenCommand.Execute(ledger.Selected);
        shots.Take("opened-voucher");
    }

    /// <summary>A template saved from a receipt and used for the next one, and a payment of VAT on the Fri tab.</summary>
    private static void BookWithATemplate(BooksViewModel books, FixedFileDialogs dialogs, Shots shots)
    {
        // A made-up service bought from abroad, whose VAT the company declares and deducts itself. It comes back every
        // month for the same amount, so it is saved as a template with its amount before it is booked.
        var vouchers = Expect<VouchersViewModel>(books.Section);
        dialogs.DocumentName = "faktura-molntjanst.pdf";
        vouchers.NewCommand.Execute(null);
        var voucher = Expect<VoucherForm>(vouchers.Panel);
        voucher.Header.Date = "10.3.2026";
        voucher.Header.Description = "Molntjänst";
        TypeReceipt(voucher.Receipt, "20,00", GeneralRate(voucher.Receipt, VatCode.ForeignServicePurchase), ItServices);
        voucher.Documents.AttachCommand.Execute(null);
        voucher.Templates.SaveAmount = true;
        voucher.Templates.SaveCommand.Execute(null);
        ExpectSaved(voucher.Templates.Problem, "The template");
        shots.Take("template-saved", wholePage: true);

        // The next month's invoice, filled in from the template and given its date. Its document is still to be attached.
        Book(voucher);
        voucher.Templates.Chosen = voucher.Templates.Templates.Single();
        voucher.Templates.FillCommand.Execute(null);
        voucher.Header.Date = "10.4.2026";
        shots.Take("from-template", wholePage: true);

        // A made-up payment of last year's VAT on the Fri tab, which has no VAT code.
        dialogs.DocumentName = "kontoutdrag-februari.pdf";
        voucher.IsFreeTab = true;
        voucher.Header.Date = "27.2.2026";
        voucher.Header.Description = "Betalning av momsen för 2025";
        TypeLine(voucher.Free.Rows[0], OutputVat, "215,20", "");
        TypeLine(voucher.Free.Rows[1], Bank, "", "215,20");
        voucher.Documents.AttachCommand.Execute(null);
        Book(voucher);
    }

    /// <summary>The VAT report and three of its rows.</summary>
    private static void ShowVatReport(BooksViewModel books, Shots shots)
    {
        // The VAT report of the whole fiscal year, with the tax at the general rate, the first field, chosen.
        var vatReport = Choose<VatReportViewModel>(books, Strings.VatReport);
        var vatRows = vatReport.Rows.OfType<VatReportRow>().ToList();
        vatReport.Selected = vatRows.Single(row => row.Field == VatReturnField.GeneralRateTax);
        shots.Take("vat-report", wholePage: true);

        // A field that a company on Åland leaves empty, and why.
        vatReport.Selected = vatRows.Single(row => row.Field == VatReturnField.EuServicePurchaseTax);
        shots.Take("vat-report-aland", wholePage: true);

        // The account of the VAT owed got the payment of last year's VAT, which has no VAT code.
        vatReport.Selected = vatRows.Single(row => row.AccountNumber == OutputVat);
        shots.Take("vat-report-difference", wholePage: true);
    }

    /// <summary>The income statement and the balance sheet, before and after the debt to the owner gets its line.</summary>
    private static void ShowStatements(BooksViewModel books, ScriptedQuestion question, Shots shots)
    {
        // The income statement of the whole fiscal year, with the turnover chosen. The days are those of the huvudbok,
        // March, until Hela räkenskapsperioden is chosen.
        var incomeStatement = Choose<IncomeStatementViewModel>(books, Strings.IncomeStatement);
        incomeStatement.Period.WholeYearCommand.Execute(null);
        incomeStatement.Selected = StatementRowOf(incomeStatement, row => row.Entry.Line == StatementLine.NetTurnover);
        shots.Take("income-statement", wholePage: true);

        // The balance sheet, where the debt to the owner has no line yet, with the row of the accounts without a line chosen.
        var balanceSheet = Choose<BalanceSheetViewModel>(books, Strings.BalanceSheet);
        var unassigned = StatementRowOf(balanceSheet, row => row.Entry.Kind == StatementEntryKind.Unassigned);
        balanceSheet.Selected = unassigned;
        shots.Take("balance-sheet-unassigned", wholePage: true);

        // Enter on the account in the panel shows it in the huvudbok. The list gives the command its chosen row.
        balanceSheet.OpenCommand.Execute(unassigned.Accounts.Single(account => account.Number == OwnerLoan));
        var shownAccount = Expect<GeneralLedgerViewModel>(books.Section).Selected as LedgerRow;
        if (shownAccount?.AccountNumber != OwnerLoan)
        {
            throw new InvalidOperationException("The huvudbok does not show the account that the balance sheet opened.");
        }

        shots.Take("account-in-general-ledger", wholePage: true);

        // The debt to the owner gets its line in the chart of accounts. Something is booked on it, so its number and type
        // stay as they are, but its line can be changed. Choosing another part before the change is saved asks first.
        var chart = Choose<ChartViewModel>(books, Strings.ChartOfAccounts);
        chart.Selected = chart.Accounts.Single(row => row.Number == OwnerLoan);
        chart.ChosenAccount!.Line = StatementLine.ShortTermLiabilities;
        ChooseAnotherPartButStay(books, question);
        chart.SaveCommand.Execute(null);
        ExpectSaved(chart.EditProblem, "The line of the debt to the owner");
        shots.Take("used-account");

        // The balance sheet with every account on its line, and the period's profit in the equity chosen.
        balanceSheet = Choose<BalanceSheetViewModel>(books, Strings.BalanceSheet);
        balanceSheet.Selected = StatementRowOf(balanceSheet, row => row.Entry.Kind == StatementEntryKind.Profit);
        shots.Take("balance-sheet", wholePage: true);
    }

    /// <summary>
    /// The invoices before the invoicing is filled in, and the invoicing in the settings: first with a mistake of each
    /// kind, and then filled in. The chart has no account for the receivables, so one is added from under its list.
    /// </summary>
    private static void SetUpInvoicing(BooksViewModel books, Shots shots)
    {
        // Before the invoicing is filled in, the page says where to fill it in.
        Choose<InvoicesViewModel>(books, Strings.Invoices);
        shots.Take("invoices-not-set-up");

        // With the mistakes typed and no account for the receivables, saving asks for the account. It is added with Nytt
        // konto under its list, and what is typed stays. A number that another account has is refused, and Avbryt
        // empties the form.
        var settings = Choose<SettingsViewModel>(books, Strings.Settings);
        TypeInvoicingMistakes(settings);
        settings.SaveCommand.Execute(null);
        ExpectRefused(settings.Invoicing.AccountsError, "Invoicing without an account for the receivables");
        var receivables = settings.Invoicing.NewReceivablesAccount;
        receivables.OpenCommand.Execute(null);
        receivables.Form.Number = Bank;
        receivables.AddCommand.Execute(null);
        ExpectRefused(receivables.Form.NumberError, "A new account with the number of another");
        receivables.CancelCommand.Execute(null);
        receivables.OpenCommand.Execute(null);
        receivables.Form.Number = Receivables;
        shots.Take("new-account-for-receivables", wholePage: true);

        // Added, the account is chosen in its list, the form closes, and the errors that asked for it go away.
        receivables.AddCommand.Execute(null);
        ExpectChosen(settings.Invoicing.ReceivablesAccount, Receivables, "The account added for the receivables");
        ExpectSaved(settings.Invoicing.AccountsError, "The account added for the receivables");
        ExpectSaved(settings.Problem, "The account added for the receivables");
        settings.SaveCommand.Execute(null);
        ExpectRefused(settings.Problem, "Invoicing with a mistake of each kind");
        shots.Take("invoicing-errors", wholePage: true);

        FillInvoicing(settings);
        settings.SaveCommand.Execute(null);
        ExpectSaved(settings.Problem, "The invoicing");
    }

    /// <summary>
    /// A made-up invoice: filled in, then with mistakes, and then put right and made, with a copy of its PDF saved next
    /// to the screenshots. The form shows its errors until it is tried again, so the filled-in form is shown before the
    /// mistakes.
    /// </summary>
    private static void MakeAnInvoice(BooksViewModel books, Shots shots)
    {
        // What the mistakes below take away, typed again in the same way when the invoice is put right.
        const string CustomerAddress = "Kundgatan 2\n00100 Helsingfors";
        const string DeliveryDate = "30.4.2026";
        const string WhatWasSold = "IT-support, felsökning av e-posten";

        // An invoice of two rows, one of them of one and a half hours, with its sums under the rows.
        var invoices = Choose<InvoicesViewModel>(books, Strings.Invoices);
        var form = Expect<InvoiceForm>(invoices.Panel);
        form.CustomerName = "Kunden Ab";
        form.CustomerAddress = CustomerAddress;
        form.InvoiceDate = "4.5.2026";
        form.DeliveryDate = DeliveryDate;
        form.Rows[0].Description = WhatWasSold;
        form.Rows[0].UnitPrice = "175,00";
        form.AddRowCommand.Execute(null);
        form.Rows[1].Description = "Installation av skrivare";
        form.Rows[1].Quantity = "1,5";
        form.Rows[1].UnitPrice = "62,00";
        form.Note = "Er referens: Anna Andersson";
        shots.Take("invoice-form", wholePage: true);

        // The same invoice without the customer's address or what the first row sold, and with the work done after
        // the invoice date.
        form.CustomerAddress = "";
        form.Rows[0].Description = "";
        form.DeliveryDate = "5.5.2026";
        form.SaveCommand.Execute(null);
        ExpectRefused(form.Problem, "An invoice with three mistakes");
        shots.Take("invoice-errors", wholePage: true);

        // Put right again and made: the invoice in the list, and a copy of its PDF.
        form.CustomerAddress = CustomerAddress;
        form.Rows[0].Description = WhatWasSold;
        form.DeliveryDate = DeliveryDate;
        form.SaveCommand.Execute(null);
        ExpectSaved(form.Problem, "The invoice");
        var invoice = Expect<InvoiceDetails>(invoices.Panel);
        invoice.SaveCopyCommand.Execute(null);
        ExpectSaved(invoice.Problem, "The copy of the invoice");
        shots.Take("invoice", wholePage: true);
    }

    /// <summary>The settings, files dropped on them, the inbox and a voucher booked from it.</summary>
    private static void AddDocumentsToTheInbox(BooksViewModel books, FixedFileDialogs dialogs, ScriptedQuestion question, Shots shots)
    {
        var settings = Choose<SettingsViewModel>(books, Strings.Settings);
        shots.Take("settings", wholePage: true);

        // Files dropped on another page than the inbox, here on the settings, go to the inbox while the page stays: two
        // made-up receipts, a file that the program does not take, and the office supplies' receipt, which voucher 1 has
        // already. The notice under the heading says what became of them.
        books.DropFiles(
        [
            dialogs.MadeUpDocument("kvitto-webbhotell.pdf"),
            dialogs.MadeUpDocument("faktura-telefon.pdf"),
            dialogs.MadeUpDocument("anteckningar.docx"),
            dialogs.MadeUpDocument("kvitto-kontorsmaterial.pdf"),
        ]);
        Expect<SettingsViewModel>(books.Section);
        shots.Take("dropped");

        // A name that is typed but not saved: choosing the inbox asks first, and the owner goes on without saving.
        settings.Company.Name = "Nytt namn Ab";
        var inbox = question.Answer(goOn: true, Strings.Settings, Leaving.OtherPart, () => Choose<InboxViewModel>(books, Strings.Inbox));

        // The inbox, after one more made-up receipt was added with Lägg till filer….
        dialogs.DocumentName = "kvitto-taxi.pdf";
        inbox.AddCommand.Execute(null);
        ExpectSaved(inbox.Error, "The receipt added to the inbox");
        shots.Take("inbox");

        // Bokför… on the first receipt opens the form for a new voucher with the receipt attached.
        inbox.Rows[0].BookCommand!.Execute(null);
        var voucher = Expect<VoucherForm>(Expect<VouchersViewModel>(books.Section).Panel);
        voucher.Header.Date = "20.4.2026";
        shots.Take("from-inbox", wholePage: true);

        // The voucher is not booked, so choosing another part asks first, and the owner stays.
        ChooseAnotherPartButStay(books, question);
        shots.Take("unsaved-changes", question.Window!);
    }

    /// <summary>A backup, and the copy restored as a new file.</summary>
    private static void BackUpAndRestore(MainViewModel main, BooksViewModel books, ScriptedQuestion question, Shots shots)
    {
        // The backups: first without a folder, as in every new file, and then after a backup to a folder next to the file.
        // The voucher from the inbox is left unbooked, and the receipt stays in the inbox.
        var backup = question.Answer(goOn: true, Strings.Vouchers, Leaving.OtherPart, () => Choose<BackupViewModel>(books, Strings.Backup));
        shots.Take("backup-no-folder");

        backup.SaveCommand.Execute(null);
        ExpectSaved(backup.Problem, "The backup");
        shots.Take("backup");

        // The copy, chosen on the start page, and the new file that it is restored as.
        books.CloseCommand.Execute(null);
        PageOf<StartViewModel>(main).RestoreCommand.Execute(null);
        var restore = PageOf<RestoreViewModel>(main);
        shots.Take("restore");

        restore.SaveCommand.Execute(null);
        ExpectSaved(restore.Problem, "The restored copy");
        var restored = PageOf<BooksViewModel>(main);
        shots.Take("restored");

        // A description typed in the restored books and not booked: Stäng filen and closing the window ask first, and
        // the owner stays.
        Expect<VoucherForm>(Expect<VouchersViewModel>(restored.Section).Panel).Header.Description = "Kontorsmaterial";
        question.Answer(goOn: false, Strings.Vouchers, Leaving.File, () => restored.CloseCommand.Execute(null));
        PageOf<BooksViewModel>(main);
        if (question.Answer(goOn: false, Strings.Vouchers, Leaving.Program, () => main.MayClose(Leaving.Program)))
        {
            throw new InvalidOperationException("The window would close although the owner chose to stay.");
        }
    }
}
