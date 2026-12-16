using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Entries;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>An active account to choose in a list, shown as "1910 Bankkonto".</summary>
public sealed record AccountChoice(string Number, string Text);

/// <summary>One payment method as the user changes it.</summary>
public sealed class PaymentMethodRow : ObservableObject
{
    public PaymentMethodRow(SettingsViewModel settings, string name, string? accountNumber)
    {
        Name = name;
        AccountNumber = accountNumber;
        Accounts = settings.AccountChoices;
        RemoveCommand = new RelayCommand(() => settings.PaymentMethods.Remove(this));
    }

    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>The account the money moves through, or null until the user chooses one.</summary>
    public string? AccountNumber
    {
        get;
        set => SetProperty(ref field, value);
    }

    public IReadOnlyList<AccountChoice> Accounts { get; }

    public string? Error
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ICommand RemoveCommand { get; }
}

/// <summary>The company settings: the company, the VAT accounts and the payment methods.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private readonly Action _saved;

    /// <param name="saved">Called after the settings are saved, so that other pages can show the new name.</param>
    public SettingsViewModel(BookkeepingFile file, Action saved)
    {
        _file = file;
        _saved = saved;
        var settings = file.Settings();
        Company.Name = settings.CompanyName;
        Company.BusinessId = settings.BusinessId ?? "";
        FiscalYears = Texts.Periods(file.FiscalYears());
        AccountChoices = [.. file.Chart().Accounts.Where(a => a.IsActive).Select(a => new AccountChoice(a.Number, $"{a.Number} {a.Name}"))];
        InputVatAccount = settings.Vat.InputVatAccount;
        OutputVatAccount = settings.Vat.OutputVatAccount;
        PaymentMethods = [.. settings.PaymentMethods.Select(m => new PaymentMethodRow(this, m.Name, m.AccountNumber))];
        AddPaymentMethodCommand = new RelayCommand(() => PaymentMethods.Add(new PaymentMethodRow(this, "", accountNumber: null)));
        SaveCommand = new RelayCommand(Save);
    }

    public CompanyForm Company { get; } = new();

    public string FiscalYears { get; }

    /// <summary>The accounts that the VAT accounts and the payment methods can be: the active ones.</summary>
    public IReadOnlyList<AccountChoice> AccountChoices { get; }

    public string? InputVatAccount
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string? OutputVatAccount
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string? VatError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ObservableCollection<PaymentMethodRow> PaymentMethods { get; }

    public string? PaymentMethodsError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>What the last save did.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Says next to the save button that the settings were not saved, since the field that is wrong can be far above it.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand AddPaymentMethodCommand { get; }

    public ICommand SaveCommand { get; }

    private void Save()
    {
        Status = Problem = null;
        if (!AllAccountsChosen() || !TryUpdateSettings())
        {
            Problem = Strings.SettingsNotSaved;
            return;
        }

        // The status stays in sight while the fields are changed again, so it says when the save was, as in "kl. 16.42".
        Status = Texts.Format(Strings.SettingsSaved, DateTime.Now.ToString("H.mm", CultureInfo.InvariantCulture));
        _saved();
    }

    /// <summary>Saves the settings in the file, or shows next to each field what is wrong. Returns whether they were saved.</summary>
    private bool TryUpdateSettings()
    {
        var errors = _file.UpdateSettings(Company.Settings(
            new VatAccounts(InputVatAccount!, OutputVatAccount!),
            [.. PaymentMethods.Select(row => new PaymentMethod(row.Name.Trim(), row.AccountNumber!))]));
        ShowErrors(errors);
        return errors.Count == 0;
    }

    /// <summary>Asks for an account wherever none is chosen yet. Returns whether every account is chosen.</summary>
    private bool AllAccountsChosen()
    {
        ShowErrors([]);
        VatError = InputVatAccount is null || OutputVatAccount is null ? Strings.ChooseAccount : null;
        foreach (var row in PaymentMethods)
        {
            row.Error = row.AccountNumber is null ? Strings.ChooseAccount : null;
        }

        return VatError is null && PaymentMethods.All(row => row.Error is null);
    }

    /// <summary>Shows each error next to what it is about.</summary>
    private void ShowErrors(IReadOnlyList<SettingsError> errors)
    {
        var otherErrors = Company.ShowErrors(errors);
        VatError = otherErrors
            .Where(e => e.PaymentMethodIndex is null && e.Kind is SettingsErrorKind.UnknownAccount or SettingsErrorKind.InactiveAccount)
            .Select(Texts.SettingsError)
            .FirstOrDefault();
        PaymentMethodsError = otherErrors.Where(e => e.Kind == SettingsErrorKind.NoPaymentMethods).Select(Texts.SettingsError).FirstOrDefault();
        for (var i = 0; i < PaymentMethods.Count; i++)
        {
            PaymentMethods[i].Error = otherErrors.Where(e => e.PaymentMethodIndex == i).Select(Texts.SettingsError).FirstOrDefault();
        }
    }
}
