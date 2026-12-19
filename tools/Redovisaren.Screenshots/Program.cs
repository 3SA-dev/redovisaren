using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Redovisaren.App;
using Redovisaren.App.Resources;
using Redovisaren.App.ViewModels;
using Redovisaren.Core;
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
internal static class Program
{
    /// <summary>A made-up account that the screenshots add, for the result of earlier fiscal years.</summary>
    private const string RetainedEarnings = "2250";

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
            var dialogs = new FixedFileDialogs(Path.Combine(folder.FullName, Settings().CompanyName + BookkeepingFile.Extension));
            using var main = new MainViewModel(dialogs, RememberedPaths.In(folder.FullName));
            TakeScreenshots(main, dialogs, output);
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        return 0;
    }

    private static void TakeScreenshots(MainViewModel main, FixedFileDialogs dialogs, string output)
    {
        Save(main, output, "01-start.png");

        PageOf<StartViewModel>(main).NewFileCommand.Execute(null);
        var mistakes = PageOf<NewFileViewModel>(main);
        TypeMistakes(mistakes);
        mistakes.SaveCommand.Execute(null);
        Save(main, output, "02-new-file-errors.png", wholePage: true);

        mistakes.CancelCommand.Execute(null);
        PageOf<StartViewModel>(main).NewFileCommand.Execute(null);
        var form = PageOf<NewFileViewModel>(main);
        Fill(form);
        Save(main, output, "03-new-file.png", wholePage: true);

        form.SaveCommand.Execute(null);
        var books = PageOf<BooksViewModel>(main);
        var chart = Choose<ChartViewModel>(books, Strings.ChartOfAccounts);

        // The accounts that the vouchers below use, besides the four that every new file starts with.
        foreach (var number in new[] { Sales, ItServices, OfficeSupplies })
        {
            Add(chart, Accounts().Single(account => account.Number == number));
        }

        // Made-up long names. The first fits on its row. The second has to wrap, both in the list and in the
        // form for the chosen account, since the account added last is the chosen one. The line of the retained
        // earnings has a long name too. The debt to the owner has no line yet, as in every new file.
        Add(chart, new(RetainedEarnings, "Vinst/förlust från tidigare perioder", AccountType.Equity, line: StatementLine.RetainedEarnings));
        Add(chart, new(
            "2620",
            "Utgående moms på tjänster köpta från länder utanför EU (omvänd skatteskyldighet)",
            AccountType.Liability,
            line: StatementLine.ShortTermLiabilities));
        Save(main, output, "04-chart-of-accounts.png");

        // Made-up opening balances: first with a mistake of each kind, then with two digits swapped, and then right.
        var balances = Choose<OpeningBalancesViewModel>(books, Strings.OpeningBalances);
        Type(balances, Bank, "2 400,00", "100");
        Type(balances, RetainedEarnings, "", "-815,20");
        Type(balances, OwnerLoan, "", "3.000,00");
        Type(balances, OutputVat, "", "215,20");
        balances.SaveCommand.Execute(null);
        Save(main, output, "05-opening-balances-errors.png", wholePage: true);

        Type(balances, Bank, "2 400,00", "");
        Type(balances, RetainedEarnings, "851,20", "");
        Type(balances, OwnerLoan, "", "3000");
        balances.SaveCommand.Execute(null);
        Save(main, output, "06-opening-balances-unbalanced.png", wholePage: true);

        Type(balances, RetainedEarnings, "815,20", "");
        balances.SaveCommand.Execute(null);
        Save(main, output, "07-opening-balances.png", wholePage: true);

        // A made-up receipt with the receipt attached as a PDF. The date is typed, since the form starts with today's
        // date only while today is in the fiscal year.
        var vouchers = Choose<VouchersViewModel>(books, Strings.Vouchers);
        var voucher = Expect<VoucherForm>(vouchers.Panel);
        voucher.Header.Date = "15.3.2026";
        voucher.Header.Description = "Kontorsmaterial";
        TypeReceipt(voucher.Receipt, "12,40", GeneralRate(voucher.Receipt, VatCode.DomesticPurchase), OfficeSupplies);
        voucher.Documents.AttachCommand.Execute(null);
        Save(main, output, "08-receipt.png", wholePage: true);

        // After the booking the form waits for the next voucher. Made-up lines on the Fri tab, with a digit too few.
        Book(voucher);
        voucher.IsFreeTab = true;
        voucher.Header.Description = "Webbhotell för ett år";
        TypeLine(voucher.Free.Rows[0], ItServices, "120,00", "");
        TypeLine(voucher.Free.Rows[1], Bank, "", "12,00");
        Save(main, output, "09-free-unbalanced.png", wholePage: true);

        // Another receipt, with a date that does not exist, an amount with a letter in it and no VAT code or account.
        voucher.IsFreeTab = false;
        voucher.Header.Date = "31.2.2026";
        voucher.Header.Description = "Kontorsmaterial";
        TypeReceipt(voucher.Receipt, "12,4o", vat: null, account: null);
        voucher.SaveCommand.Execute(null);
        Save(main, output, "10-voucher-errors.png", wholePage: true);

        // The booked receipt, chosen in the list, and its correction.
        vouchers.Selected = vouchers.Rows.Single(row => row.Number == 1);
        Save(main, output, "11-voucher.png", wholePage: true);

        Expect<VoucherDetails>(vouchers.Panel).CorrectCommand.Execute(null);
        Save(main, output, "12-correction.png", wholePage: true);

        // The panel shows the correction once it is booked, and the sale below gets number 3 only if it is.
        Expect<CorrectionForm>(vouchers.Panel).SaveCommand.Execute(null);
        Expect<VoucherDetails>(vouchers.Panel);
        Save(main, output, "13-correction-booked.png", wholePage: true);

        // A made-up sale paid to the bank account, dated before the receipt, so that the dagbok shows it first.
        dialogs.DocumentName = "faktura-it-tjanster.pdf";
        vouchers.NewCommand.Execute(null);
        voucher.Header.Date = "2.3.2026";
        voucher.Header.Description = "Försäljning av IT-tjänster";
        TypeReceipt(voucher.Receipt, "251,00", GeneralRate(voucher.Receipt, VatCode.DomesticSale), Sales, paymentAccount: Bank);
        voucher.Documents.AttachCommand.Execute(null);
        Book(voucher);

        Choose<JournalViewModel>(books, Strings.Journal);
        Save(main, output, "14-journal.png", wholePage: true);

        // The huvudbok for March, after an end date outside the fiscal year was typed first.
        var ledger = Choose<GeneralLedgerViewModel>(books, Strings.GeneralLedger);
        ledger.Period.From = "1.3.2026";
        ledger.Period.To = "31.3.2027";
        ledger.Period.ShowCommand.Execute(null);
        Save(main, output, "15-period-error.png");

        ledger.Period.To = "31.3.2026";
        ledger.Period.ShowCommand.Execute(null);
        Save(main, output, "16-general-ledger.png", wholePage: true);

        // Enter on the sale's first row, which is on the bank account, opens the sale on the vouchers page. The list
        // gives the command its chosen row.
        ledger.Selected = ledger.Rows.First(row => row.VoucherNumber == 3);
        ledger.OpenCommand.Execute(ledger.Selected);
        Save(main, output, "17-opened-voucher.png");

        // A made-up service bought from abroad, whose VAT the company declares and deducts itself. It comes back every
        // month for the same amount, so it is saved as a template with its amount before it is booked.
        vouchers = Expect<VouchersViewModel>(books.Section);
        dialogs.DocumentName = "faktura-molntjanst.pdf";
        vouchers.NewCommand.Execute(null);
        voucher = Expect<VoucherForm>(vouchers.Panel);
        voucher.Header.Date = "10.3.2026";
        voucher.Header.Description = "Molntjänst";
        TypeReceipt(voucher.Receipt, "20,00", GeneralRate(voucher.Receipt, VatCode.ForeignServicePurchase), ItServices);
        voucher.Documents.AttachCommand.Execute(null);
        voucher.Templates.SaveAmount = true;
        SaveTemplate(voucher.Templates);
        Save(main, output, "18-template-saved.png", wholePage: true);

        // The next month's invoice, filled in from the template and given its date. Its document is still to be attached.
        Book(voucher);
        voucher.Templates.Chosen = voucher.Templates.Templates.Single();
        voucher.Templates.FillCommand.Execute(null);
        voucher.Header.Date = "10.4.2026";
        Save(main, output, "19-from-template.png", wholePage: true);

        // A made-up payment of last year's VAT on the Fri tab, which has no VAT code.
        dialogs.DocumentName = "kontoutdrag-februari.pdf";
        voucher.IsFreeTab = true;
        voucher.Header.Date = "27.2.2026";
        voucher.Header.Description = "Betalning av momsen för 2025";
        TypeLine(voucher.Free.Rows[0], OutputVat, "215,20", "");
        TypeLine(voucher.Free.Rows[1], Bank, "", "215,20");
        voucher.Documents.AttachCommand.Execute(null);
        Book(voucher);

        // The VAT report of the whole fiscal year, with the tax at the general rate, the first field, chosen.
        var vatReport = Choose<VatReportViewModel>(books, Strings.VatReport);
        var vatRows = vatReport.Rows.OfType<VatReportRow>().ToList();
        vatReport.Selected = vatRows.Single(row => row.Field == VatReturnField.GeneralRateTax);
        Save(main, output, "20-vat-report.png", wholePage: true);

        // A field that a company on Åland leaves empty, and why.
        vatReport.Selected = vatRows.Single(row => row.Field == VatReturnField.EuServicePurchaseTax);
        Save(main, output, "21-vat-report-aland.png", wholePage: true);

        // The account of the VAT owed got the payment of last year's VAT, which has no VAT code.
        vatReport.Selected = vatRows.Single(row => row.AccountNumber == OutputVat);
        Save(main, output, "22-vat-report-difference.png", wholePage: true);

        // The income statement of the whole fiscal year, with the turnover chosen. The days are those of the huvudbok,
        // March, until Hela räkenskapsperioden is chosen.
        var incomeStatement = Choose<IncomeStatementViewModel>(books, Strings.IncomeStatement);
        incomeStatement.Period.WholeYearCommand.Execute(null);
        incomeStatement.Selected = StatementRowOf(incomeStatement, row => row.Entry.Line == StatementLine.NetTurnover);
        Save(main, output, "23-income-statement.png", wholePage: true);

        // The balance sheet, where the debt to the owner has no line yet, with the row of the accounts without a line chosen.
        var balanceSheet = Choose<BalanceSheetViewModel>(books, Strings.BalanceSheet);
        var unassigned = StatementRowOf(balanceSheet, row => row.Entry.Kind == StatementEntryKind.Unassigned);
        balanceSheet.Selected = unassigned;
        Save(main, output, "24-balance-sheet-unassigned.png", wholePage: true);

        // Enter on the account in the panel shows it in the huvudbok. The list gives the command its chosen row.
        balanceSheet.OpenCommand.Execute(unassigned.Accounts.Single(account => account.Number == OwnerLoan));
        var shownAccount = Expect<GeneralLedgerViewModel>(books.Section).Selected as LedgerRow;
        if (shownAccount?.AccountNumber != OwnerLoan)
        {
            throw new InvalidOperationException("The huvudbok does not show the account that the balance sheet opened.");
        }

        Save(main, output, "25-account-in-general-ledger.png", wholePage: true);

        // The debt to the owner gets its line in the chart of accounts. Something is booked on it, so its number and type
        // stay as they are, but its line can be changed.
        chart = Choose<ChartViewModel>(books, Strings.ChartOfAccounts);
        chart.Selected = chart.Accounts.Single(row => row.Number == OwnerLoan);
        chart.Edit!.Line = StatementLine.ShortTermLiabilities;
        chart.SaveCommand.Execute(null);
        Save(main, output, "26-used-account.png");

        // The balance sheet with every account on its line, and the period's profit in the equity chosen.
        balanceSheet = Choose<BalanceSheetViewModel>(books, Strings.BalanceSheet);
        balanceSheet.Selected = StatementRowOf(balanceSheet, row => row.Entry.Kind == StatementEntryKind.Profit);
        Save(main, output, "27-balance-sheet.png", wholePage: true);

        Choose<SettingsViewModel>(books, Strings.Settings);
        Save(main, output, "28-settings.png", wholePage: true);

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
        Save(main, output, "29-dropped.png");

        // The inbox, after one more made-up receipt was added with Lägg till filer….
        var inbox = Choose<InboxViewModel>(books, Strings.Inbox);
        dialogs.DocumentName = "kvitto-taxi.pdf";
        inbox.AddCommand.Execute(null);
        Save(main, output, "30-inbox.png");

        // Bokför… on the first receipt opens the form for a new voucher with the receipt attached.
        inbox.Rows[0].BookCommand!.Execute(null);
        voucher = Expect<VoucherForm>(Expect<VouchersViewModel>(books.Section).Panel);
        voucher.Header.Date = "20.4.2026";
        Save(main, output, "31-from-inbox.png", wholePage: true);

        // The backups: first without a folder, as in every new file, and then after a backup to a folder next to the file.
        var backup = Choose<BackupViewModel>(books, Strings.Backup);
        Save(main, output, "32-backup-no-folder.png");

        backup.SaveCommand.Execute(null);
        Save(main, output, "33-backup.png");

        // The copy, chosen on the start page, and the new file that it is restored as.
        books.CloseCommand.Execute(null);
        PageOf<StartViewModel>(main).RestoreCommand.Execute(null);
        var restore = PageOf<RestoreViewModel>(main);
        Save(main, output, "34-restore.png");

        restore.SaveCommand.Execute(null);
        PageOf<BooksViewModel>(main);
        Save(main, output, "35-restored.png");
    }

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
    /// An account chosen the way the owner chooses it: in the list that the form offers, which has the active accounts
    /// in the chart. An account that is not in the list stops the tool here.
    /// </summary>
    private static string ChosenAccount(IReadOnlyList<AccountChoice> choices, string number) =>
        choices.SingleOrDefault(choice => choice.Number == number)?.Number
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
    /// Books what the form holds, the way the owner would. A voucher that the later steps need and that is not booked
    /// stops the tool here, rather than at a later step that cannot find it. The message has the sentence under the
    /// button, and the error under the receipt's lines if there is one, such as a VAT code that does not fit the
    /// account.
    /// </summary>
    private static void Book(VoucherForm voucher)
    {
        voucher.SaveCommand.Execute(null);
        if (voucher.Problem is { } problem)
        {
            throw new InvalidOperationException($"The voucher was not booked: {problem} {voucher.Receipt.LinesError}");
        }
    }

    /// <summary>
    /// Saves what the Kvitto tab holds as a template, the way the owner would. A template that is not saved stops the tool
    /// here, with the sentence under the button.
    /// </summary>
    private static void SaveTemplate(ReceiptTemplates templates)
    {
        templates.SaveCommand.Execute(null);
        if (templates.Problem is { } problem)
        {
            throw new InvalidOperationException($"The template was not saved: {problem}");
        }
    }

    /// <summary>A page, or a panel on a page, which the step expects to be a <typeparamref name="TPage"/>.</summary>
    private static TPage Expect<TPage>(object page)
        where TPage : class =>
        page as TPage
        ?? throw new InvalidOperationException($"Expected {typeof(TPage).Name}, but the program shows {page.GetType().Name}.");

    /// <summary>
    /// Draws the program's window, on the page it shows now, to a PNG file. With <paramref name="wholePage"/>,
    /// the window is drawn as tall as the page, so that a form that scrolls shows all of its fields.
    /// </summary>
    private static void Save(MainViewModel main, string output, string name, bool wholePage = false)
    {
        var window = new MainWindow();

        // The window's size includes its title bar and frame, which the page does not get.
        var frame = SystemParameters.WindowNonClientFrameThickness;
        var width = window.Width - frame.Left - frame.Right;
        var height = window.Height - frame.Top - frame.Bottom;
        var content = (UIElement)window.Content;
        window.Content = null;

        var page = new Border
        {
            Background = SystemColors.WindowBrush,
            Child = content,
            DataContext = main,
        };
        LayOut(page, width, height);
        if (wholePage)
        {
            page.Measure(new Size(width, double.PositiveInfinity));
            height = Math.Max(height, page.DesiredSize.Height);
            LayOut(page, width, height);
        }

        const double dpi = 96 * 1.5;
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * dpi / 96),
            (int)Math.Ceiling(height * dpi / 96),
            dpi,
            dpi,
            PixelFormats.Pbgra32);
        bitmap.Render(page);

        var path = Path.Combine(output, name);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Wrote {path} ({bitmap.PixelWidth}x{bitmap.PixelHeight})"));
    }

    /// <summary>Lays out the page at a size, and lets WPF finish what it does after a layout, such as filling lists.</summary>
    private static void LayOut(UIElement page, double width, double height)
    {
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.Dispatcher.Invoke(page.UpdateLayout, DispatcherPriority.Background);
    }
}

/// <summary>File windows that are never shown: they always choose the same files, in the folder of the bookkeeping file.</summary>
internal sealed class FixedFileDialogs(string filePath) : IFileDialogs
{
    private string Folder => Path.GetDirectoryName(filePath)!;

    /// <summary>The bookkeeping file, or once it is made, a file next to it for a restored copy.</summary>
    public string? ChooseNewFile(string companyName) =>
        File.Exists(filePath) ? Path.Combine(Folder, companyName + " återställd" + BookkeepingFile.Extension) : filePath;

    public string? ChooseFileToOpen() => filePath;

    /// <summary>The name of the made-up document that <see cref="ChooseDocument"/> and <see cref="ChooseDocuments"/> choose.</summary>
    public string DocumentName { get; set; } = "kvitto-kontorsmaterial.pdf";

    /// <summary>The made-up document named <see cref="DocumentName"/>.</summary>
    public string? ChooseDocument() => MadeUpDocument(DocumentName);

    /// <summary>The made-up document named <see cref="DocumentName"/>, as the only file chosen.</summary>
    public IReadOnlyList<string> ChooseDocuments() => [MadeUpDocument(DocumentName)];

    /// <summary>
    /// A made-up document next to the bookkeeping file. Only its type and size are checked, so a few bytes do. Its name
    /// is in it too, so that each document is a document of its own, and the same name gives the same document.
    /// </summary>
    public string MadeUpDocument(string name)
    {
        var path = Path.Combine(Folder, name);
        File.WriteAllText(path, $"%PDF-1.4\n% Ett påhittat underlag för skärmbilderna: {name}\n%%EOF\n");
        return path;
    }

    /// <summary>A folder next to the bookkeeping file, which stands for a USB stick.</summary>
    public string? ChooseBackupFolder(string? current) => Directory.CreateDirectory(Path.Combine(Folder, "kopior")).FullName;

    /// <summary>The newest copy in the backup folder.</summary>
    public string? ChooseBackupCopy(string? folder) =>
        Directory.GetFiles(folder ?? throw new InvalidOperationException("No backup folder is chosen."), "*" + BackupFolder.Extension)
            .MaxBy(BackupFolder.TakenAt);
}
