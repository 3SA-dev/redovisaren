using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A part of the books that the user chooses on the left, such as the chart of accounts.</summary>
/// <param name="Name">The part's name in the list.</param>
/// <param name="Open">Makes the part's page, or brings it up to date, from the file as it is now.</param>
public sealed record BooksSection(string Name, Func<ObservableObject> Open)
{
    /// <summary>The name, which a screen reader says for the part, since it says what an item's text is.</summary>
    public override string ToString() => Name;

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
    private readonly IUnsavedChangesQuestion _question;
    private readonly BooksSection _vouchers;
    private readonly BooksSection _generalLedger;
    private BooksSection _selectedSection;
    private ObservableObject _section;

    /// <param name="backup">The backups of the file, which the Backup page and the notice at the top share.</param>
    /// <param name="question">Asks before a page with changes that are not saved goes away.</param>
    public BooksViewModel(MainViewModel main, BookkeepingFile file, IFileDialogs dialogs, BackupViewModel backup, IUnsavedChangesQuestion question)
    {
        _file = file;
        _question = question;
        Backup = backup;

        // The reports show the fiscal year that vouchers are booked in. The dagbok, the huvudbok, the income statement
        // and the balance sheet share the days they show, so that an account that a statement shows in the huvudbok has
        // the same amounts there. The VAT report has days of its own, the whole fiscal year to begin with, so that days
        // chosen to compare a bank statement are never declared by mistake. Only the report on the screen is read again
        // when its days change: another is read when it is chosen.
        var year = file.CurrentFiscalYear();
        var period = new ReportPeriodForm(year);
        var journal = new JournalViewModel(file, period, OpenFromReport);
        var generalLedger = new GeneralLedgerViewModel(file, period, OpenFromReport);
        var incomeStatement = new IncomeStatementViewModel(file, period, OpenFromReport);
        var balanceSheet = new BalanceSheetViewModel(file, period, OpenFromReport);
        var vatPeriod = new ReportPeriodForm(year);
        var vatReport = new VatReportViewModel(file, vatPeriod, OpenFromReport);
        period.Changed += RefreshShownReport;
        vatPeriod.Changed += RefreshShownReport;

        _vouchers = new BooksSection(Strings.Vouchers, () => new VouchersViewModel(file, dialogs));
        _generalLedger = BooksSection.Kept(Strings.GeneralLedger, generalLedger, generalLedger.Refresh);
        Sections =
        [
            _vouchers,
            new BooksSection(Strings.Inbox, () => new InboxViewModel(file, dialogs, BookFromInbox)),
            new BooksSection(Strings.Invoices, () => new InvoicesViewModel(file, dialogs)),
            BooksSection.Kept(Strings.Journal, journal, journal.Refresh),
            _generalLedger,
            BooksSection.Kept(Strings.IncomeStatement, incomeStatement, incomeStatement.Refresh),
            BooksSection.Kept(Strings.BalanceSheet, balanceSheet, balanceSheet.Refresh),
            BooksSection.Kept(Strings.VatReport, vatReport, vatReport.Refresh),
            new BooksSection(Strings.OpeningBalances, () => new OpeningBalancesViewModel(file)),
            new BooksSection(Strings.ChartOfAccounts, () => new ChartViewModel(file)),
            new BooksSection(Strings.Settings, () => new SettingsViewModel(file, saved: () => OnPropertyChanged(nameof(CompanyName)))),
            BooksSection.Kept(Strings.Backup, backup, backup.Refresh),
        ];
        _selectedSection = Sections[0];
        _section = _selectedSection.Open();
        NewCommand = new RelayCommand(() => (Section as IListWithPanel)?.NewCommand.Execute(null), () => Section is IListWithPanel);
        CloseCommand = new RelayCommand(main.CloseFile);
    }

    public string CompanyName => _file.Settings().CompanyName;

    /// <summary>The fiscal year and where the file is.</summary>
    public string Details => Texts.Format(Strings.FileDetails, Texts.Periods(_file.FiscalYears()), _file.Path);

    /// <summary>The backups, for the notice at the top of the window.</summary>
    public BackupViewModel Backup { get; }

    public IReadOnlyList<BooksSection> Sections { get; }

    /// <summary>
    /// The chosen part. Its page is read again each time it is chosen. A page with changes that are not saved stays if
    /// the owner chooses to keep them, and the list then chooses its part again (see BooksView.xaml.cs).
    /// </summary>
    public BooksSection SelectedSection
    {
        get => _selectedSection;
        set
        {
            // The list can lose its selection, for example with Ctrl and a click; the page stays then.
            if (value is null || value == _selectedSection || !MayLeave(Leaving.OtherPart))
            {
                return;
            }

            _selectedSection = value;
            OnPropertyChanged();
            DropNotice = null;
            Section = value.Open();
        }
    }

    /// <summary>The page of the chosen part, as its <see cref="BooksSection.Open"/> made it. App.xaml says how each kind of page looks.</summary>
    public ObservableObject Section
    {
        get => _section;
        private set => SetProperty(ref _section, value);
    }

    /// <summary>
    /// Shows the form for a new item on the page that shows, such as a voucher, if the page has one. It is a key of the
    /// books and not of the page, so that it works also while the list of parts has the cursor.
    /// </summary>
    public ICommand NewCommand { get; }

    public ICommand CloseCommand { get; }

    /// <summary>What became of files that were dropped on another page than the inbox, or null.</summary>
    public InboxIntake? DropNotice
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasDropNotice));
            }
        }
    }

    /// <summary>Whether the notice about dropped files shows. It goes away when another part is chosen.</summary>
    public bool HasDropNotice => DropNotice is not null;

    /// <summary>
    /// Takes files that the owner drops on the window. While the vouchers page shows the form for a new voucher, they are
    /// attached to the voucher, and on the inbox they are added there. On any other page they go to the inbox while the
    /// page stays, since leaving it would lose what the owner has typed on it and not saved, and the notice under the
    /// heading says what became of them.
    /// </summary>
    public void DropFiles(IReadOnlyList<string> paths)
    {
        if (Section is VouchersViewModel vouchers && vouchers.TryAttachDropped(paths))
        {
            return;
        }

        if (Section is InboxViewModel inbox)
        {
            inbox.Add(paths);
            return;
        }

        DropNotice = DocumentIntake.AddToInbox(_file, paths);
    }

    /// <summary>
    /// Whether the page that shows may go away. If it has changes that are not saved, the owner is asked first, and the
    /// page stays unless the owner chooses to lose them.
    /// </summary>
    /// <param name="leaving">What the owner is about to do.</param>
    public bool MayLeave(Leaving leaving) =>
        Section is not IFormPage { HasUnsavedChanges: true } page
        || _question.MayLose(SelectedSection.Name, leaving, page.WhatStays);

    /// <summary>Reads the report on the screen again, when the days it shows have changed.</summary>
    private void RefreshShownReport(object? sender, EventArgs e) => (Section as ReportViewModel)?.Refresh();

    /// <summary>
    /// Shows what a row of a report opens: a voucher on the vouchers page, chosen in the list with its documents, or an
    /// account in the huvudbok, for the same days, with the account chosen.
    /// </summary>
    private void OpenFromReport(RowTarget target)
    {
        switch (target)
        {
            case VoucherTarget voucher:
                Open<VouchersViewModel>(_vouchers, vouchers => vouchers.Show(voucher.Number));
                break;
            case AccountTarget account:
                Open<GeneralLedgerViewModel>(_generalLedger, ledger => ledger.ShowAccount(account.Number));
                break;
        }
    }

    /// <summary>Opens the form for a new voucher on the vouchers page, with a document from the inbox attached.</summary>
    private void BookFromInbox(DocumentInfo document) => Open<VouchersViewModel>(_vouchers, vouchers => vouchers.NewWith(document));

    /// <summary>Chooses a part of the books, and does something on its page.</summary>
    /// <typeparam name="TPage">The view model of the part's page.</typeparam>
    private void Open<TPage>(BooksSection section, Action<TPage> use)
    {
        SelectedSection = section;
        if (Section is TPage page)
        {
            use(page);
        }
    }
}
