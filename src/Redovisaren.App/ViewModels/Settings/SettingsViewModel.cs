using System.Collections.ObjectModel;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A row on the settings page with a name that must differ from the other names in its list, and an error shown under
/// the row. The payment methods and the templates are such rows.
/// </summary>
public abstract class NamedRow : ObservableObject
{
    protected NamedRow(string name)
    {
        Name = name;
    }

    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string? Error
    {
        get;
        set => SetProperty(ref field, value);
    }
}

/// <summary>One payment method as the user changes it. Its account is chosen in the page's list of accounts.</summary>
public sealed class PaymentMethodRow : NamedRow
{
    public PaymentMethodRow(SettingsViewModel settings, string name, string? accountNumber)
        : base(name)
    {
        AccountNumber = accountNumber;
        RemoveCommand = new RelayCommand(() => settings.PaymentMethods.Remove(this));
    }

    /// <summary>The account the money moves through, or null until the user chooses one.</summary>
    public string? AccountNumber
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ICommand RemoveCommand { get; }
}

/// <summary>
/// One template as the user changes it. Only its name can change here; the rest is changed by saving the template again
/// on the Kvitto tab.
/// </summary>
public sealed class TemplateRow : NamedRow
{
    private readonly EntryTemplate _template;

    /// <param name="summary">What the template fills in besides its name (see <see cref="Texts.TemplateSummary"/>).</param>
    public TemplateRow(SettingsViewModel settings, EntryTemplate template, string summary)
        : base(template.Name)
    {
        _template = template;
        Summary = summary;
        RemoveCommand = new RelayCommand(() => settings.Templates.Remove(this));
    }

    public string Summary { get; }

    public ICommand RemoveCommand { get; }

    /// <summary>The template with its name as it is typed now.</summary>
    public EntryTemplate Template => _template with { Name = Name.Trim() };
}

/// <summary>The company settings: the company, the VAT accounts, the payment methods, the templates and the invoicing.</summary>
public sealed class SettingsViewModel : ObservableObject, IFormPage
{
    private readonly BookkeepingFile _file;
    private readonly Action _saved;

    /// <summary>The settings as the page showed them when it was opened or last saved (see <see cref="ShownSettings"/>).</summary>
    private CompanySettings _savedSettings;

    /// <summary>Whether an account was added to the chart from the page (see <see cref="AddAccount"/>).</summary>
    private bool _accountAdded;

    /// <param name="saved">Called after the settings are saved, so that other pages can show the new name.</param>
    public SettingsViewModel(BookkeepingFile file, Action saved)
    {
        _file = file;
        _saved = saved;
        var settings = file.Settings();
        Company.Name = settings.CompanyName;
        Company.BusinessId = settings.BusinessId ?? "";
        FiscalYears = Texts.Periods(file.FiscalYears());
        var chart = file.Chart();
        InputVatAccount = settings.Vat.InputVatAccount;
        OutputVatAccount = settings.Vat.OutputVatAccount;
        PaymentMethods = [.. settings.PaymentMethods.Select(m => new PaymentMethodRow(this, m.Name, m.AccountNumber))];
        AddPaymentMethodCommand = new RelayCommand(() => PaymentMethods.Add(new PaymentMethodRow(this, "", accountNumber: null)));
        Templates = [.. settings.Templates.Select(t => new TemplateRow(this, t, Texts.TemplateSummary(t, chart, settings)))];
        Invoicing = new InvoicingForm(settings.Invoicing, nextNumber: file.NewestInvoiceNumber() + 1, AddAccount);
        ShowAccounts(chart);
        SaveCommand = new RelayCommand(Save);

        // What is already wrong, such as a template saved before its VAT code had to fit its account, shows from the
        // start, since the settings cannot be saved until it is put right.
        ShowErrors(CompanySettingsValidator.Validate(settings, chart));
        _savedSettings = ShownSettings();
    }

    public CompanyForm Company { get; } = new();

    public string FiscalYears { get; }

    /// <summary>The accounts that the VAT accounts and the payment methods can be: the active ones.</summary>
    public IReadOnlyList<Choice<string>> AccountChoices
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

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

    public ObservableCollection<TemplateRow> Templates { get; }

    public InvoicingForm Invoicing { get; }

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

    /// <summary>
    /// Whether something on the page is changed since it was opened or last saved, or typed in a form for a new account
    /// that is not added.
    /// </summary>
    public bool HasUnsavedChanges => !Same(ShownSettings(), _savedSettings) || Invoicing.HasNewAccountInput;

    /// <summary>
    /// That the accounts added from the page stay in the chart although the changes are lost, when any was added: they
    /// are added at once.
    /// </summary>
    public string? WhatStays => _accountAdded ? Strings.AddedAccountsStay : null;

    private void Save()
    {
        Status = Problem = null;
        if (!AllAccountsChosen() || !TryUpdateSettings())
        {
            Problem = Strings.SettingsNotSaved;
            return;
        }

        _savedSettings = ShownSettings();
        Status = Texts.SavedNow(Strings.SettingsSaved);
        _saved();
    }

    /// <summary>
    /// Adds the account that a form for a new account describes to the chart in the file at once, without saving the
    /// rest of the page, and makes the lists of accounts again, so that the account is in each list that takes it.
    /// Returns the account, or null after showing next to the form's fields what is wrong.
    /// </summary>
    private Account? AddAccount(AccountForm form)
    {
        if (form.TryAddTo(_file) is not { } account)
        {
            return null;
        }

        _accountAdded = true;

        // A refused save was often about the account that was missing. The next save checks the whole page again.
        Problem = null;
        ShowAccounts(_file.Chart());
        return account;
    }

    /// <summary>
    /// Makes every list of accounts on the page from a chart. A list that is made again keeps the account chosen in it
    /// (see <see cref="Choice{T}"/>).
    /// </summary>
    private void ShowAccounts(ChartOfAccounts chart)
    {
        AccountChoices = AccountChoice.Of(chart.ActiveAccounts);
        Invoicing.ShowAccounts(chart);
    }

    /// <summary>Saves the settings in the file, or shows next to each field what is wrong. Returns whether they were saved.</summary>
    private bool TryUpdateSettings()
    {
        var errors = _file.UpdateSettings(ShownSettings());
        ShowErrors(errors);
        return errors.Count == 0;
    }

    /// <summary>
    /// The settings as the page shows them, the way they are saved: without the spaces around what is typed. An account
    /// that is not chosen yet is empty, which the settings are not saved with (see <see cref="AllAccountsChosen"/>).
    /// </summary>
    private CompanySettings ShownSettings() => Company.Settings(
        new VatAccounts(InputVatAccount ?? "", OutputVatAccount ?? ""),
        [.. PaymentMethods.Select(row => new PaymentMethod(row.Name.Trim(), row.AccountNumber ?? ""))],
        [.. Templates.Select(row => row.Template)],
        Invoicing.Settings());

    /// <summary>
    /// Whether two settings are the same. A record compares its lists by reference, so the lists are compared item by
    /// item, and the rest by the record.
    /// </summary>
    private static bool Same(CompanySettings first, CompanySettings second) =>
        first with { PaymentMethods = second.PaymentMethods, Templates = second.Templates } == second
        && first.PaymentMethods.SequenceEqual(second.PaymentMethods)
        && first.Templates.SequenceEqual(second.Templates);

    /// <summary>Asks for an account wherever none is chosen yet. Returns whether every account is chosen.</summary>
    private bool AllAccountsChosen()
    {
        ShowErrors([]);
        VatError = InputVatAccount is null || OutputVatAccount is null ? Strings.ChooseAccount : null;
        foreach (var row in PaymentMethods)
        {
            row.Error = row.AccountNumber is null ? Strings.ChooseAccount : null;
        }

        var invoicingAccountsChosen = Invoicing.AccountsChosen();
        return VatError is null && PaymentMethods.All(row => row.Error is null) && invoicingAccountsChosen;
    }

    /// <summary>Shows each error next to what it is about.</summary>
    private void ShowErrors(IReadOnlyList<SettingsError> errors)
    {
        Company.ShowErrors(errors);
        VatError = Texts.FirstSettingsError(errors, e => e.Part == SettingsPart.VatAccounts);
        PaymentMethodsError = Texts.FirstSettingsError(errors, e => e is { Part: SettingsPart.PaymentMethods, Index: null });
        ShowRowErrors(PaymentMethods, SettingsPart.PaymentMethods);
        ShowRowErrors(Templates, SettingsPart.Templates);
        Invoicing.ShowErrors(errors);

        void ShowRowErrors(IReadOnlyList<NamedRow> rows, SettingsPart part)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                rows[i].Error = Texts.FirstSettingsError(errors, e => e.Part == part && e.Index == i);
            }
        }
    }
}
