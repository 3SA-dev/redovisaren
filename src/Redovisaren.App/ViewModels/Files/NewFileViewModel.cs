using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>An account that every new file starts with, because VAT and payments are booked on it.</summary>
/// <param name="label">What the account is for, such as "Bankkonto".</param>
/// <param name="hint">A short explanation under the label.</param>
/// <param name="type">The type, which is given: the bank account is always an asset, and so on.</param>
/// <param name="name">The name the account gets unless the user writes another.</param>
/// <param name="line">
/// The line of the bokslut that the account gets, which the owner can change in the chart of accounts, or null when it
/// depends on the company.
/// </param>
public sealed class StartingAccount(string label, string hint, AccountType type, string name, StatementLine? line)
{
    public string Label { get; } = label;

    public string Hint { get; } = hint;

    public string TypeName { get; } = Texts.TypeName(type);

    public AccountForm Form { get; } = new() { Type = type, Name = name, Line = line };
}

/// <summary>
/// The form for a new bookkeeping file: the company, the first fiscal year and the four accounts
/// that the settings need. The file also gets two payment methods, which can be changed later.
/// </summary>
public sealed class NewFileViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public NewFileViewModel(MainViewModel main)
    {
        _main = main;

        var thisYear = DateTime.Today.Year;
        YearStart = DateText.Format(new DateOnly(thisYear, 1, 1));
        YearEnd = DateText.Format(new DateOnly(thisYear, 12, 31));

        // The VAT is settled within a year. Whether the debt to the owner is paid back within a year depends on the
        // company, so the owner chooses its line.
        Bank = new(Strings.BankAccountLabel, Strings.BankAccountHint, AccountType.Asset, Strings.BankAccountName, StatementLine.CashAndBank);
        OwnerLoan = new(Strings.OwnerLoanLabel, Strings.OwnerLoanHint, AccountType.Liability, Strings.OwnerLoanName, line: null);
        InputVat = new(Strings.InputVatLabel, Strings.InputVatHint, AccountType.Asset, Strings.InputVatName, StatementLine.Receivables);
        OutputVat = new(Strings.OutputVatLabel, Strings.OutputVatHint, AccountType.Liability, Strings.OutputVatName, StatementLine.ShortTermLiabilities);
        StartingAccounts = [Bank, OwnerLoan, InputVat, OutputVat];

        SaveCommand = new RelayCommand(Create);
        CancelCommand = new RelayCommand(main.ShowStart);
    }

    public CompanyForm Company { get; } = new();

    public string YearStart
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string YearEnd
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string? YearError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public StartingAccount Bank { get; }

    public StartingAccount OwnerLoan { get; }

    public StartingAccount InputVat { get; }

    public StartingAccount OutputVat { get; }

    /// <summary>The four accounts, in the order the form shows them.</summary>
    public IReadOnlyList<StartingAccount> StartingAccounts { get; }

    /// <summary>Which payment methods the new file gets.</summary>
    public string PaymentMethodsHint { get; } =
        Texts.Format(Strings.StartingPaymentMethodsHint, Strings.BankPaymentMethodName, Strings.PrivatePaymentMethodName);

    /// <summary>What stops the file from being made, said next to the buttons.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>Checks the form, asks where to save the file, makes it and shows it.</summary>
    private void Create()
    {
        // A sentence from an earlier try goes away while the owner chooses where to save the file.
        Problem = null;
        var accounts = TryBuildAccounts();
        var year = TryBuildYear();
        var settings = NewSettings();
        var settingsErrors = CheckSettings(settings, accounts);
        if (accounts is null || year is null || settingsErrors.Count > 0)
        {
            // The button can be far below the field that is wrong, so a sentence next to it says that no file was
            // made, or what is wrong when no field shows it.
            Problem = settingsErrors.Where(e => e.Part != SettingsPart.Company).Select(Texts.SettingsError).FirstOrDefault()
                ?? Strings.FileNotCreated;
            return;
        }

        Problem = _main.SaveNewFile(settings.CompanyName, path => BookkeepingFile.Create(path, settings, accounts, year));
    }

    /// <summary>The four accounts, each checked against the ones before it. Null if any of them is wrong.</summary>
    private List<Account>? TryBuildAccounts()
    {
        var accounts = new List<Account>();
        foreach (var starting in StartingAccounts)
        {
            if (starting.Form.TryBuild(new ChartOfAccounts(accounts)) is { } account)
            {
                accounts.Add(account);
            }
        }

        return accounts.Count == StartingAccounts.Count ? accounts : null;
    }

    private FiscalYear? TryBuildYear()
    {
        if (!DateText.TryParsePeriod(YearStart, YearEnd, out var start, out var end))
        {
            YearError = Strings.DateFormatError;
            return null;
        }

        var error = FiscalYear.Check(start, end);
        YearError = error is { } kind ? Texts.FiscalYearError(kind) : null;
        return error is null ? new FiscalYear(start, end) : null;
    }

    /// <summary>The settings of the new file, with the two payment methods that every file starts with.</summary>
    private CompanySettings NewSettings() =>
        Company.Settings(
            new VatAccounts(InputVat.Form.TrimmedNumber, OutputVat.Form.TrimmedNumber),
            [
                new PaymentMethod(Strings.BankPaymentMethodName, Bank.Form.TrimmedNumber),
                new PaymentMethod(Strings.PrivatePaymentMethodName, OwnerLoan.Form.TrimmedNumber),
            ],
            templates: []);

    /// <summary>
    /// Checks the settings against the four accounts and shows next to the company's fields what is wrong with them.
    /// Returns what is wrong, or nothing while an account is wrong: the settings cannot find that account either, and
    /// that is shown next to the account already.
    /// </summary>
    private IReadOnlyList<SettingsError> CheckSettings(CompanySettings settings, List<Account>? accounts)
    {
        var errors = CompanySettingsValidator.Validate(settings, new ChartOfAccounts(accounts ?? []));
        Company.ShowErrors(errors);
        return accounts is null ? [] : errors;
    }
}
