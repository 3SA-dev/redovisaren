using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>An account that every new file starts with, because VAT and payments are booked on it.</summary>
/// <param name="label">What the account is for, such as "Bankkonto".</param>
/// <param name="hint">A short explanation under the label.</param>
/// <param name="type">The type, which is given: the bank account is always an asset, and so on.</param>
/// <param name="name">The name the account gets unless the user writes another.</param>
public sealed class StartingAccount(string label, string hint, AccountType type, string name)
{
    public string Label { get; } = label;

    public string Hint { get; } = hint;

    public string TypeName { get; } = Texts.TypeName(type);

    public AccountForm Form { get; } = new() { Type = type, Name = name };
}

/// <summary>
/// The form for a new bookkeeping file: the company, the first fiscal year and the four accounts
/// that the settings need. The file also gets two payment methods, which can be changed later.
/// </summary>
public sealed class NewFileViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly IFileDialogs _dialogs;

    public NewFileViewModel(MainViewModel main, IFileDialogs dialogs)
    {
        _main = main;
        _dialogs = dialogs;

        var thisYear = DateTime.Today.Year;
        YearStart = DateText.Format(new DateOnly(thisYear, 1, 1));
        YearEnd = DateText.Format(new DateOnly(thisYear, 12, 31));

        Bank = new(Strings.BankAccountLabel, Strings.BankAccountHint, AccountType.Asset, Strings.BankAccountName);
        OwnerLoan = new(Strings.OwnerLoanLabel, Strings.OwnerLoanHint, AccountType.Liability, Strings.OwnerLoanName);
        InputVat = new(Strings.InputVatLabel, Strings.InputVatHint, AccountType.Asset, Strings.InputVatName);
        OutputVat = new(Strings.OutputVatLabel, Strings.OutputVatHint, AccountType.Liability, Strings.OutputVatName);
        StartingAccounts = [Bank, OwnerLoan, InputVat, OutputVat];

        CreateCommand = new RelayCommand(Create);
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

    public ICommand CreateCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>Checks the form, asks where to save the file, makes it and shows it.</summary>
    private void Create()
    {
        Problem = null;
        var accounts = TryBuildAccounts();
        var year = TryBuildYear();
        var settings = TryBuildSettings(accounts);
        if (accounts is null || year is null || settings is null)
        {
            // The button can be far below the field that is wrong, so a sentence next to it says that no file was
            // made. TryBuildSettings may already have put a problem there that no field shows, and that one stays.
            Problem ??= Strings.FileNotCreated;
            return;
        }

        if (_dialogs.ChooseNewFile(settings.CompanyName) is not { } path)
        {
            return;
        }

        if (CloudFolders.Contain(path))
        {
            Problem = Strings.FileInCloudFolder;
            return;
        }

        try
        {
            _main.Show(BookkeepingFile.Create(path, settings, accounts, year));
        }
        catch (BookkeepingFileException e)
        {
            Problem = Texts.Format(Strings.CannotCreateFile, Texts.FileError(e));
        }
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
        if (!DateText.TryParse(YearStart, out var start) || !DateText.TryParse(YearEnd, out var end))
        {
            YearError = Strings.DateFormatError;
            return null;
        }

        var error = FiscalYear.Check(start, end);
        YearError = error is { } kind ? Texts.FiscalYearError(kind) : null;
        return error is null ? new FiscalYear(start, end) : null;
    }

    /// <summary>The settings of the new file, with the two payment methods that every file starts with.</summary>
    private CompanySettings? TryBuildSettings(List<Account>? accounts)
    {
        var settings = Company.Settings(
            new VatAccounts(InputVat.Form.TrimmedNumber, OutputVat.Form.TrimmedNumber),
            [
                new PaymentMethod(Strings.BankPaymentMethodName, Bank.Form.TrimmedNumber),
                new PaymentMethod(Strings.PrivatePaymentMethodName, OwnerLoan.Form.TrimmedNumber),
            ]);
        var errors = CompanySettingsValidator.Validate(settings, new ChartOfAccounts(accounts ?? []));
        var otherErrors = Company.ShowErrors(errors);
        if (accounts is null)
        {
            // While an account is wrong the settings cannot find it either, which is shown next to the account already.
            return null;
        }

        Problem = otherErrors.Select(Texts.SettingsError).FirstOrDefault();
        return errors.Count == 0 ? settings : null;
    }
}
