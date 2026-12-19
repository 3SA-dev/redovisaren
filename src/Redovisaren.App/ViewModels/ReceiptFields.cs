using System.Runtime.CompilerServices;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The Kvitto tab: a receipt as the owner reads it, with the amount, the VAT code, the account and who paid. The
/// program works out the VAT and shows the lines it will book while the fields are filled in.
/// </summary>
public sealed class ReceiptFields : ObservableObject
{
    private readonly VoucherBooks _books;

    /// <summary>The voucher's date, which decides the VAT rate, or null while it is not a date.</summary>
    private DateOnly? _date;

    public ReceiptFields(VoucherBooks books, DateOnly? date)
    {
        _books = books;
        ShowDate(date);
    }

    /// <summary>The amount on the receipt: with VAT on a Finnish receipt, and the invoice amount on a foreign service.</summary>
    public string Amount
    {
        get;
        set => SetInput(ref field, value);
    } = "";

    public string? AmountError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public IReadOnlyList<VatChoice> VatChoices { get; } = VatChoice.All();

    public VatChoice? Vat
    {
        get;
        set => SetInput(ref field, value);
    }

    public string? VatError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public IReadOnlyList<AccountChoice> Accounts => _books.AccountChoices;

    /// <summary>The cost or income account, or null until the owner chooses one.</summary>
    public string? AccountNumber
    {
        get;
        set => SetInput(ref field, value);
    }

    public string? AccountError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public IReadOnlyList<PaymentMethod> PaymentMethods => _books.Settings.PaymentMethods;

    /// <summary>Who paid, or where the money came in.</summary>
    public PaymentMethod? PaymentMethod
    {
        get;
        set => SetInput(ref field, value);
    }

    public string? PaymentMethodError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The lines that will be booked, or none while a field is missing.</summary>
    public IReadOnlyList<LineRow> Lines
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasLines));
            }
        }
    } = [];

    public bool HasLines => Lines.Count > 0;

    /// <summary>Whether the receipt's own fields are empty. Who paid is left out, since it stays from the last receipt.</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Amount) && Vat is null && AccountNumber is null;

    /// <summary>What is needed before the lines show, while a field is missing.</summary>
    public string? LinesHint
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Why the fields give no lines, such as a VAT code for sales on a cost account.</summary>
    public string? LinesError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Follows the voucher's date, which decides the VAT rates.</summary>
    /// <param name="date">The date, or null while it is not a date.</param>
    public void ShowDate(DateOnly? date)
    {
        _date = date;
        foreach (var choice in VatChoices)
        {
            choice.ShowRateOn(date);
        }

        UpdateLines();
    }

    /// <summary>
    /// The lines of the receipt, or null after saying next to each field what is missing. Without a date there are no
    /// lines; the date field says so.
    /// </summary>
    public IReadOnlyList<VoucherLine>? TryBuildLines()
    {
        AmountError = Money.TryParse(Amount, out _) ? null : Strings.AmountNotAnAmount;
        ShowMissingChoices();

        // An error in how the fields go together is shown under the lines already, as soon as the fields are filled in.
        return _date is { } date ? Build(date)?.Draft?.Lines : null;
    }

    /// <summary>
    /// A template of the receipt with a name, or null after saying next to each field what is missing. The amount is
    /// only needed, and saved, with <paramref name="withAmount"/>.
    /// </summary>
    public EntryTemplate? TryBuildTemplate(string name, bool withAmount)
    {
        Money? amount = withAmount && Money.TryParse(Amount, out var typed) ? typed : null;
        AmountError = withAmount && amount is null ? Strings.AmountNotAnAmount : null;
        ShowMissingChoices();
        if (AmountError is not null || Vat is not { } vat || AccountNumber is not { } accountNumber || PaymentMethod is not { } paidWith)
        {
            return null;
        }

        return new EntryTemplate(name, accountNumber, paidWith.AccountNumber, vat.Code, vat.Kind, amount);
    }

    /// <summary>
    /// Fills in the fields from a template: its VAT code and account, the payment method that goes through its counter
    /// account, and its amount. A template without an amount empties the amount, so that the amount of another receipt is
    /// never booked by mistake. The errors from before go away, since they were about other values.
    /// </summary>
    public void Fill(EntryTemplate template)
    {
        Amount = template.Amount?.ToString() ?? "";
        Vat = VatChoices.FirstOrDefault(choice => choice.Code == template.VatCode && choice.Kind == template.RateKind);
        AccountNumber = template.AccountNumber;
        PaymentMethod = _books.Settings.PaymentMethodOf(template);
        AmountError = VatError = AccountError = null;
        PaymentMethodError = PaymentMethod is null
            ? Texts.Format(Strings.TemplatePaymentMethodGone, Texts.Account(_books.Chart, template.CounterAccountNumber))
            : null;
    }

    /// <summary>
    /// Empties the fields for the next receipt. Who paid stays, since receipts often come several from one
    /// statement, while the amount, the VAT code and the account are the receipt's own.
    /// </summary>
    public void Clear()
    {
        Amount = "";
        Vat = null;
        AccountNumber = null;
        AmountError = VatError = AccountError = PaymentMethodError = null;
    }

    /// <summary>Says next to each list where nothing is chosen that a choice is needed.</summary>
    private void ShowMissingChoices()
    {
        VatError = Vat is null ? Strings.ChooseVatCode : null;
        AccountError = AccountNumber is null ? Strings.ChooseAccount : null;
        PaymentMethodError = PaymentMethod is null ? Strings.ChoosePaymentMethod : null;
    }

    /// <summary>Sets a field that the lines are made from, and shows the lines again if it changed.</summary>
    private void SetInput<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
    {
        if (SetProperty(ref field, value, propertyName))
        {
            UpdateLines();
        }
    }

    /// <summary>Shows the lines that the fields give, or what is missing or wrong.</summary>
    private void UpdateLines()
    {
        var result = _date is { } date ? Build(date) : null;
        Lines = result?.Draft is { } draft ? LineRow.For(draft.Lines, _books.Chart) : [];
        LinesHint = result is null ? Strings.ReceiptLinesHint : null;
        LinesError = result?.Error is { } error ? Texts.EntryError(error) : null;
    }

    /// <summary>Makes the lines of the receipt on a date, or returns null while a field is missing or not an amount.</summary>
    private EntryResult? Build(DateOnly date)
    {
        if (!Money.TryParse(Amount, out var amount) || Vat is not { } vat || AccountNumber is not { } accountNumber || PaymentMethod is not { } paidWith)
        {
            return null;
        }

        // The account is one of the choices, which come from the chart. If it were missing, booking would say so.
        var direction = _books.Chart.TryGet(accountNumber, out var account) ? EntryDirections.For(account.Type) : EntryDirection.Expense;

        // The description is the form's, so the entry gets none; only its lines are used.
        var entry = new SimpleEntry(date, "", direction, amount, accountNumber, paidWith.AccountNumber, vat.Code, vat.Kind);
        return SimpleEntryBuilder.Build(entry, _books.Settings.Vat, VatRateTable.Finland);
    }
}
