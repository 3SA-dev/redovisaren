using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A part of the books that the user chooses on the left, such as the chart of accounts.</summary>
/// <param name="Name">The part's name in the list.</param>
/// <param name="Open">Makes the part's page, or brings it up to date, from the file as it is now.</param>
public sealed record BooksSection(string Name, Func<ObservableObject> Open)
{
    /// <summary>A part whose page keeps what the user chose on it, and is brought up to date each time it is chosen.</summary>
    /// <param name="name">The part's name in the list.</param>
    /// <param name="page">The page.</param>
    /// <param name="refresh">Brings the page up to date from the file as it is now.</param>
    public static BooksSection Kept(string name, ObservableObject page, Action refresh) =>
        new(name, () =>
        {
            refresh();
            return page;
        });
}

/// <summary>The books in the open file: the parts to choose from on the left, and the chosen part.</summary>
public sealed class BooksViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private readonly BooksSection _vouchers;
    private BooksSection _selectedSection;
    private ObservableObject _section;

    /// <param name="backup">The backups of the file, which the Backup page and the notice at the top share.</param>
    public BooksViewModel(MainViewModel main, BookkeepingFile file, IFileDialogs dialogs, BackupViewModel backup)
    {
        _file = file;
        Backup = backup;

        // The reports show the fiscal year that vouchers are booked in. The dagbok and the huvudbok share the days they
        // show. The VAT report has days of its own, the whole fiscal year to begin with, so that days chosen to compare
        // a bank statement are never declared by mistake. Only the report on the screen is read again when its days
        // change: another is read when it is chosen.
        var year = file.CurrentFiscalYear();
        var period = new ReportPeriodForm(year);
        var journal = new JournalViewModel(file, period, ShowVoucher);
        var generalLedger = new GeneralLedgerViewModel(file, period, ShowVoucher);
        var vatPeriod = new ReportPeriodForm(year);
        var vatReport = new VatReportViewModel(file, vatPeriod, ShowVoucher);
        period.Changed += RefreshShownReport;
        vatPeriod.Changed += RefreshShownReport;

        _vouchers = new BooksSection(Strings.Vouchers, () => new VouchersViewModel(file, dialogs));
        Sections =
        [
            _vouchers,
            BooksSection.Kept(Strings.Journal, journal, journal.Refresh),
            BooksSection.Kept(Strings.GeneralLedger, generalLedger, generalLedger.Refresh),
            BooksSection.Kept(Strings.VatReport, vatReport, vatReport.Refresh),
            new BooksSection(Strings.OpeningBalances, () => new OpeningBalancesViewModel(file)),
            new BooksSection(Strings.ChartOfAccounts, () => new ChartViewModel(file)),
            new BooksSection(Strings.Settings, () => new SettingsViewModel(file, saved: () => OnPropertyChanged(nameof(CompanyName)))),
            BooksSection.Kept(Strings.Backup, backup, backup.Refresh),
        ];
        _selectedSection = Sections[0];
        _section = _selectedSection.Open();
        CloseCommand = new RelayCommand(main.CloseFile);
    }

    public string CompanyName => _file.Settings().CompanyName;

    /// <summary>The fiscal year and where the file is.</summary>
    public string Details => Texts.Format(Strings.FileDetails, Texts.Periods(_file.FiscalYears()), _file.Path);

    /// <summary>The backups, for the notice at the top of the window.</summary>
    public BackupViewModel Backup { get; }

    public IReadOnlyList<BooksSection> Sections { get; }

    /// <summary>The chosen part. Its page is read again each time it is chosen.</summary>
    public BooksSection SelectedSection
    {
        get => _selectedSection;
        set
        {
            // The list can lose its selection, for example with Ctrl and a click; the page stays then.
            if (value is not null && SetProperty(ref _selectedSection, value))
            {
                Section = value.Open();
            }
        }
    }

    /// <summary>
    /// The page of the chosen part: a <see cref="VouchersViewModel"/>, the <see cref="JournalViewModel"/>, the
    /// <see cref="GeneralLedgerViewModel"/>, the <see cref="VatReportViewModel"/>, an <see cref="OpeningBalancesViewModel"/>,
    /// a <see cref="ChartViewModel"/>, a <see cref="SettingsViewModel"/> or the <see cref="BackupViewModel"/>.
    /// </summary>
    public ObservableObject Section
    {
        get => _section;
        private set => SetProperty(ref _section, value);
    }

    public ICommand CloseCommand { get; }

    /// <summary>Reads the report on the screen again, when the days it shows have changed.</summary>
    private void RefreshShownReport(object? sender, EventArgs e) => (Section as ReportViewModel)?.Refresh();

    /// <summary>Shows a voucher that a report opens: on the vouchers page, chosen in the list, with its documents.</summary>
    private void ShowVoucher(int number) => OpenVouchers(vouchers => vouchers.Show(number));

    /// <summary>Chooses the vouchers page, and does something on it.</summary>
    private void OpenVouchers(Action<VouchersViewModel> use)
    {
        SelectedSection = _vouchers;
        if (Section is VouchersViewModel vouchers)
        {
            use(vouchers);
        }
    }
}
