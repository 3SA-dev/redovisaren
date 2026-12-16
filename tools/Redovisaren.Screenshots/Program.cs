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
            using var main = new MainViewModel(dialogs, RecentFile.In(folder.FullName));
            TakeScreenshots(main, dialogs.FilePath, output);
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        return 0;
    }

    private static void TakeScreenshots(MainViewModel main, string filePath, string output)
    {
        Save(main, output, "1-start.png");

        PageOf<StartViewModel>(main).NewFileCommand.Execute(null);
        var mistakes = PageOf<NewFileViewModel>(main);
        TypeMistakes(mistakes);
        mistakes.CreateCommand.Execute(null);
        Save(main, output, "2-new-file-errors.png", wholePage: true);

        mistakes.CancelCommand.Execute(null);
        PageOf<StartViewModel>(main).NewFileCommand.Execute(null);
        var form = PageOf<NewFileViewModel>(main);
        Fill(form);
        Save(main, output, "3-new-file.png", wholePage: true);

        form.CreateCommand.Execute(null);
        var books = PageOf<BooksViewModel>(main);
        var chart = Choose<ChartViewModel>(books, Strings.ChartOfAccounts);
        Add(chart, Accounts().Single(account => account.Number == OfficeSupplies));
        // Made-up long names. The first fits on its row. The second has to wrap, both in the list and in the
        // form for the chosen account, since the account added last is the chosen one.
        Add(chart, new(RetainedEarnings, "Vinst/förlust från tidigare perioder", AccountType.Equity));
        Add(chart, new("2620", "Utgående moms på tjänster köpta från länder utanför EU (omvänd skatteskyldighet)", AccountType.Liability));
        Save(main, output, "4-chart-of-accounts.png");

        // Made-up opening balances: first with a mistake of each kind, then with two digits swapped, and then right.
        var balances = Choose<OpeningBalancesViewModel>(books, Strings.OpeningBalances);
        Type(balances, Bank, "2 400,00", "100");
        Type(balances, RetainedEarnings, "", "-815,20");
        Type(balances, OwnerLoan, "", "3.000,00");
        Type(balances, OutputVat, "", "215,20");
        balances.SaveCommand.Execute(null);
        Save(main, output, "5-opening-balances-errors.png", wholePage: true);

        Type(balances, Bank, "2 400,00", "");
        Type(balances, RetainedEarnings, "851,20", "");
        Type(balances, OwnerLoan, "", "3000");
        balances.SaveCommand.Execute(null);
        Save(main, output, "6-opening-balances-unbalanced.png", wholePage: true);

        Type(balances, RetainedEarnings, "815,20", "");
        balances.SaveCommand.Execute(null);
        Save(main, output, "7-opening-balances.png", wholePage: true);

        // Vouchers come in a later version of the program, so the purchase is booked straight in the file.
        books.CloseCommand.Execute(null);
        using (var file = BookkeepingFile.Open(filePath))
        {
            if (!file.Book(Year2026(), Purchase(12.40m)).Succeeded)
            {
                throw new InvalidOperationException("The made-up purchase could not be booked.");
            }
        }

        PageOf<StartViewModel>(main).OpenFileCommand.Execute(null);
        books = PageOf<BooksViewModel>(main);
        chart = Choose<ChartViewModel>(books, Strings.ChartOfAccounts);
        chart.Selected = chart.Accounts.Single(row => row.Number == OfficeSupplies);
        Save(main, output, "8-used-account.png");

        Choose<SettingsViewModel>(books, Strings.Settings);
        Save(main, output, "9-settings.png", wholePage: true);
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
        chart.AddCommand.Execute(null);
    }

    /// <summary>Types an opening balance in the row of an account, the way the owner would.</summary>
    private static void Type(OpeningBalancesViewModel page, string account, string debit, string credit)
    {
        var row = page.Rows.Single(row => row.Number == account);
        row.Debit = debit;
        row.Credit = credit;
    }

    /// <summary>The page the program shows now.</summary>
    private static TPage PageOf<TPage>(MainViewModel main)
        where TPage : ObservableObject => Expect<TPage>(main.Page);

    /// <summary>Chooses a part of the books on the left, the way the owner would, and returns its page.</summary>
    private static TPage Choose<TPage>(BooksViewModel books, string name)
        where TPage : ObservableObject
    {
        books.SelectedSection = books.Sections.Single(section => section.Name == name);
        return Expect<TPage>(books.Section);
    }

    /// <summary>A page, which the step expects to be a <typeparamref name="TPage"/>.</summary>
    private static TPage Expect<TPage>(ObservableObject page)
        where TPage : ObservableObject =>
        page as TPage
        ?? throw new InvalidOperationException($"Expected the page {typeof(TPage).Name}, but the program shows {page.GetType().Name}.");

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

/// <summary>File windows that are never shown: they always choose the same file.</summary>
internal sealed class FixedFileDialogs(string filePath) : IFileDialogs
{
    public string FilePath { get; } = filePath;

    public string? ChooseNewFile(string companyName) => FilePath;

    public string? ChooseFileToOpen() => FilePath;

    /// <summary>A made-up receipt next to the bookkeeping file. Only its type and size are checked, so a few bytes do.</summary>
    public string? ChooseDocument()
    {
        var path = Path.Combine(Path.GetDirectoryName(FilePath)!, "kvitto-kontorsmaterial.pdf");
        File.WriteAllText(path, "%PDF-1.4\n% Ett påhittat kvitto för skärmbilderna.\n%%EOF\n");
        return path;
    }
}
