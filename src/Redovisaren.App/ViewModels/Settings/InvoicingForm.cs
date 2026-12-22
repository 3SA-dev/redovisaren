using System.Globalization;
using System.Runtime.CompilerServices;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Invoicing;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The invoicing part of the settings as the owner types it: the company's address, where and when the customers pay,
/// the accounts that invoices are booked on and the first invoice's number. With every text field empty, the company
/// makes no invoices with the program, whatever accounts are chosen: a chosen account cannot be emptied again. An
/// account that the chart lacks can be added from under its list (see <see cref="NewAccountForList"/>). The lists of
/// accounts are empty until the page makes them with <see cref="ShowAccounts"/>.
/// </summary>
public sealed class InvoicingForm : ObservableObject
{
    /// <param name="settings">The invoicing as it is saved, or null when there is none.</param>
    /// <param name="nextNumber">
    /// The number of the next invoice once there are invoices, when the first number can no longer change, or null.
    /// </param>
    /// <param name="addAccount">
    /// What the forms for a new account add the account with (see <see cref="NewAccountForList"/>). It also makes the
    /// lists of accounts again with <see cref="ShowAccounts"/>, before the form chooses the account in its list.
    /// </param>
    public InvoicingForm(InvoiceSettings? settings, int? nextNumber, Func<AccountForm, Account?> addAccount)
    {
        NewSalesAccount = new(InvoiceSettings.NewSalesAccount, Strings.NewSalesAccountName, addAccount, number => SalesAccount = number);
        NewReceivablesAccount = new(
            InvoiceSettings.NewReceivablesAccount, Strings.NewReceivablesAccountName, addAccount, number => ReceivablesAccount = number);
        if (settings is not null)
        {
            Address = settings.Address;
            Iban = BankAccounts.FormatIban(settings.Iban);
            Bic = settings.Bic ?? "";
            PaymentTermDays = settings.PaymentTermDays.ToString(CultureInfo.InvariantCulture);
            SalesAccount = settings.SalesAccountNumber;
            ReceivablesAccount = settings.ReceivablesAccountNumber;
            FirstNumber = settings.FirstNumber.ToString(CultureInfo.InvariantCulture);
            Contact = settings.Contact ?? "";
        }

        CanChangeFirstNumber = nextNumber is null;
        FirstNumberHint = nextNumber is { } next ? Texts.Format(Strings.NextInvoiceNumberHint, next) : Strings.FirstInvoiceNumberHint;
    }

    public IReadOnlyList<Choice<string>> SalesAccountChoices
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    public IReadOnlyList<Choice<string>> ReceivablesAccountChoices
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>The form under the list of the sales account for an account that the list lacks.</summary>
    public NewAccountForList NewSalesAccount { get; }

    /// <summary>The form under the list of the receivables account for an account that the list lacks.</summary>
    public NewAccountForList NewReceivablesAccount { get; }

    /// <summary>Whether a form for a new account has something typed in it, which is lost unless the account is added.</summary>
    public bool HasNewAccountInput => NewSalesAccount.HasInput || NewReceivablesAccount.HasInput;

    /// <summary>The company's address on the invoices, one line per row.</summary>
    public string Address
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? AddressError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string Iban
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? IbanError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string Bic
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? BicError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string PaymentTermDays
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? PaymentTermError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The revenue account of the sales, or null until the owner chooses one.</summary>
    public string? SalesAccount
    {
        get;
        set => SetAccount(ref field, value);
    }

    /// <summary>The account of the receivables, or null until the owner chooses one.</summary>
    public string? ReceivablesAccount
    {
        get;
        set => SetAccount(ref field, value);
    }

    /// <summary>Why an account cannot be used, said under both accounts, since the sentence names the account.</summary>
    public string? AccountsError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string FirstNumber
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    /// <summary>Whether the first number can change, which is until the first invoice is made.</summary>
    public bool CanChangeFirstNumber { get; }

    /// <summary>Which number to type, or once there are invoices, which number the next one gets.</summary>
    public string FirstNumberHint { get; }

    public string? FirstNumberError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string Contact
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    /// <summary>
    /// The invoicing as the page shows it, the way it is saved: without spaces around what is typed, with the bank details
    /// in capitals without spaces, and an empty BIC or contact left out. Null when every text field is empty. An account
    /// that is not chosen is empty, and a number that is not a whole number is -1, which the settings refuse as they
    /// refuse a number out of range.
    /// </summary>
    public InvoiceSettings? Settings() => IsEmpty ? null : new InvoiceSettings(
        TypedText.Lines(Address),
        BankAccounts.Normalize(Iban),
        string.IsNullOrWhiteSpace(Bic) ? null : BankAccounts.Normalize(Bic),
        WholeNumber(PaymentTermDays),
        SalesAccount ?? "",
        ReceivablesAccount ?? "",
        WholeNumber(FirstNumber),
        TypedText.Optional(Contact));

    /// <summary>Makes the lists of accounts from a chart: when the page opens, and again after an account is added to it.</summary>
    public void ShowAccounts(ChartOfAccounts chart)
    {
        SalesAccountChoices = AccountChoice.Of(InvoiceSettings.SalesAccountsIn(chart));
        ReceivablesAccountChoices = AccountChoice.Of(InvoiceSettings.ReceivablesAccountsIn(chart));
    }

    /// <summary>
    /// Asks for the accounts where none is chosen, unless every text field is empty. Returns whether the accounts are chosen.
    /// </summary>
    public bool AccountsChosen()
    {
        AccountsError = !IsEmpty && (SalesAccount is null || ReceivablesAccount is null) ? Strings.ChooseAccount : null;
        return AccountsError is null;
    }

    /// <summary>
    /// Sets a chosen account. An error under the accounts was about the accounts as they were, so it is checked again
    /// when one changes: it stays while an account is still missing, and the next save says whether a new choice can be
    /// used.
    /// </summary>
    private void SetAccount(ref string? field, string? value, [CallerMemberName] string propertyName = "")
    {
        if (SetProperty(ref field, value, propertyName) && AccountsError is not null)
        {
            AccountsChosen();
        }
    }

    /// <summary>Shows next to the fields the errors that are about the invoicing.</summary>
    public void ShowErrors(IReadOnlyList<SettingsError> errors)
    {
        AddressError = ErrorOf(SettingsErrorKind.MissingAddress);
        IbanError = ErrorOf(SettingsErrorKind.InvalidIban);
        BicError = ErrorOf(SettingsErrorKind.InvalidBic);
        PaymentTermError = ErrorOf(SettingsErrorKind.InvalidPaymentTerm);
        FirstNumberError = ErrorOf(SettingsErrorKind.InvalidFirstNumber);

        // Only the errors about the accounts name an account.
        AccountsError = Texts.FirstSettingsError(errors, e => e is { Part: SettingsPart.Invoicing, AccountNumber: not null });

        string? ErrorOf(SettingsErrorKind kind) => Texts.FirstSettingsError(errors, e => e.Part == SettingsPart.Invoicing && e.Kind == kind);
    }

    /// <summary>
    /// Whether every text field is empty, so that the company makes no invoices with the program. The accounts do not
    /// count, since a list cannot be emptied once an account is chosen in it, also by mistake with the keyboard.
    /// </summary>
    private bool IsEmpty => new[] { Address, Iban, Bic, PaymentTermDays, FirstNumber, Contact }.All(string.IsNullOrWhiteSpace);

    /// <summary>A whole number as typed, or -1 when the text is not one.</summary>
    private static int WholeNumber(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
