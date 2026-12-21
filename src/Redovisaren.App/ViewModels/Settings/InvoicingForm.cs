using System.Globalization;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Invoicing;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The invoicing part of the settings as the owner types it: the company's address, where and when the customers pay,
/// the accounts that invoices are booked on and the first invoice's number. With every field empty, the company makes
/// no invoices with the program.
/// </summary>
public sealed class InvoicingForm : ObservableObject
{
    /// <param name="settings">The invoicing as it is saved, or null when there is none.</param>
    /// <param name="accountChoices">The accounts that can be chosen: the active ones.</param>
    /// <param name="nextNumber">
    /// The number of the next invoice once there are invoices, when the first number can no longer change, or null.
    /// </param>
    public InvoicingForm(InvoiceSettings? settings, IReadOnlyList<Choice<string>> accountChoices, int? nextNumber)
    {
        AccountChoices = accountChoices;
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

    public IReadOnlyList<Choice<string>> AccountChoices { get; }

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
        set => SetProperty(ref field, value);
    }

    /// <summary>The account of the receivables, or null until the owner chooses one.</summary>
    public string? ReceivablesAccount
    {
        get;
        set => SetProperty(ref field, value);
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
    /// in capitals without spaces, and an empty BIC or contact left out. Null when every field is empty. An account that
    /// is not chosen is empty, and a number that is not a whole number is -1, which the settings refuse as they refuse a
    /// number out of range.
    /// </summary>
    public InvoiceSettings? Settings() => IsEmpty ? null : new InvoiceSettings(
        Address.ReplaceLineEndings("\n").Trim(),
        BankAccounts.Normalize(Iban),
        string.IsNullOrWhiteSpace(Bic) ? null : BankAccounts.Normalize(Bic),
        WholeNumber(PaymentTermDays),
        SalesAccount ?? "",
        ReceivablesAccount ?? "",
        WholeNumber(FirstNumber),
        string.IsNullOrWhiteSpace(Contact) ? null : Contact.Trim());

    /// <summary>
    /// Asks for the accounts where none is chosen, unless every field is empty. Returns whether the accounts are chosen.
    /// </summary>
    public bool AccountsChosen()
    {
        AccountsError = !IsEmpty && (SalesAccount is null || ReceivablesAccount is null) ? Strings.ChooseAccount : null;
        return AccountsError is null;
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

    /// <summary>Whether every field is empty, so that the company makes no invoices with the program.</summary>
    private bool IsEmpty =>
        new[] { Address, Iban, Bic, PaymentTermDays, FirstNumber, Contact }.All(string.IsNullOrWhiteSpace)
        && SalesAccount is null
        && ReceivablesAccount is null;

    /// <summary>A whole number as typed, or -1 when the text is not one.</summary>
    private static int WholeNumber(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
