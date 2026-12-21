using System.Collections.ObjectModel;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;
using Redovisaren.Pdf;

namespace Redovisaren.App.ViewModels;

/// <summary>A line under the rows of the form for a new invoice, such as the VAT, with its amount.</summary>
/// <param name="Name">What the line is, such as "Moms 25,5 %".</param>
/// <param name="Amount">The amount with the euro sign.</param>
/// <param name="IsTotal">Whether it is what the customer pays, which is in bold.</param>
public sealed record SumLine(string Name, string Amount, bool IsTotal = false);

/// <summary>
/// The form for a new invoice: the customer, the dates, the rows and a note, with the sums while the rows are typed.
/// The invoice can be previewed as a PDF any number of times. It is made once: it gets the next number, its PDF is stored
/// and its sale is booked with the PDF as the underlag, and then it can no longer be changed.
/// </summary>
public sealed class InvoiceForm : ObservableObject
{
    private readonly VoucherBooks _books;
    private readonly Action<int> _created;

    // The sums of the typed rows, which the form shows, or null while a row or the delivery date is not typed.
    private InvoiceSums? _sums;

    /// <param name="books">Where invoices are booked, with the settings that they are made with.</param>
    /// <param name="created">Called with the invoice's number after the form has made an invoice.</param>
    public InvoiceForm(VoucherBooks books, Action<int> created)
    {
        _books = books;
        _created = created;

        // An invoice is often made the day the work is done. Outside the fiscal year the owner types the delivery date.
        var today = DateOnly.FromDateTime(DateTime.Today);
        InvoiceDate = DateText.Format(today);
        DeliveryDate = books.Year.Contains(today) ? DateText.Format(today) : "";

        // The sums follow the rows that are added and removed, and what is typed on them.
        Rows.CollectionChanged += (_, _) => UpdateSums();
        AddRow();
        AddRowCommand = new RelayCommand(AddRow);

        // The buttons can be pressed once something is typed, so that a press shows what is missing. The emptied form
        // after an invoice is made cannot be pressed, so a double-click makes one invoice.
        PreviewCommand = new RelayCommand(Preview, () => IsReady && HasUnsavedChanges);
        SaveCommand = new RelayCommand(Create, () => IsReady && HasUnsavedChanges);
        ShowNextNumber();
    }

    /// <summary>Whether invoices can be made, which is once the invoicing is filled in in the settings.</summary>
    public bool IsReady => _books.Settings.Invoicing is not null;

    /// <summary>What to do before invoices can be made, while the invoicing is not filled in in the settings.</summary>
    public string? SetupHint => IsReady ? null : Strings.InvoicingNotSetUp;

    public string CustomerName
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? CustomerNameError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The customer's address, one line per row.</summary>
    public string CustomerAddress
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? CustomerAddressError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string InvoiceDate
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string? InvoiceDateError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The day the work was done, which decides the VAT rate and the date of the voucher.</summary>
    public string DeliveryDate
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                UpdateSums();
            }
        }
    }

    public string? DeliveryDateError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ObservableCollection<InvoiceRowForm> Rows { get; } = [];

    /// <summary>Why the rows cannot be on an invoice, such as that there are none.</summary>
    public string? RowsError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>More information for the customer, such as the customer's reference, or empty for none.</summary>
    public string Note
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    /// <summary>The tax base, the VAT and what the customer pays, or none while the rows or the delivery date are not typed.</summary>
    public IReadOnlyList<SumLine> Sums => _sums is { } sums
        ?
        [
            new SumLine(Strings.TaxBaseRow, Texts.Euros(sums.TaxBase)),
            new SumLine(Texts.VatRow(sums.VatPercent), Texts.Euros(sums.Vat)),
            new SumLine(Strings.InvoiceTotalRow, Texts.Euros(sums.Total), IsTotal: true),
        ]
        : [];

    /// <summary>When the sums show, while they do not.</summary>
    public string? SumsHint => _sums is null ? Strings.InvoiceSumsHint : null;

    /// <summary>What making the invoice does, with the number it gets, or null while invoices cannot be made.</summary>
    public string? NextNumberHint
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Says next to the buttons why the invoice was not made or previewed.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand AddRowCommand { get; }

    public ICommand PreviewCommand { get; }

    /// <summary>Makes the invoice. Ctrl+Enter does it anywhere in the form.</summary>
    public ICommand SaveCommand { get; }

    /// <summary>Whether anything is typed that would be lost with the form. The dates and the quantities do not count, since they start filled in.</summary>
    public bool HasUnsavedChanges =>
        !string.IsNullOrWhiteSpace(CustomerName)
        || !string.IsNullOrWhiteSpace(CustomerAddress)
        || !string.IsNullOrWhiteSpace(Note)
        || Rows.Any(row => row.HasInput);

    private void Preview()
    {
        if (TryPrepare() is not { } invoice)
        {
            Problem = Strings.InvoiceNotPreviewed;
            return;
        }

        if (Write(invoice, number: null) is { } pdf)
        {
            Problem = DocumentViewer.Open(Strings.InvoicePreviewFileName, pdf);
        }
    }

    /// <summary>
    /// Makes the invoice: gives it the next number, writes its PDF, and stores the PDF and books the sale in one go, so
    /// that nothing is stored when anything is refused.
    /// </summary>
    private void Create()
    {
        if (TryPrepare() is not { } invoice)
        {
            Problem = Strings.InvoiceNotCreated;
            return;
        }

        var number = _books.File.NextInvoiceNumber();
        if (Write(invoice, number) is not { } pdf)
        {
            return;
        }

        var description = Texts.Format(Strings.InvoiceVoucherDescription, number, invoice.Draft.CustomerName);
        var entry = invoice.Voucher(description, _books.Chart);
        if (entry.Draft is not { } voucher)
        {
            Problem = Texts.EntryError(entry.Error!.Value);
            return;
        }

        var fileName = Texts.Format(Strings.InvoiceFileName, number);
        var result = _books.File.CreateInvoice(_books.Year, number, invoice, voucher, fileName, pdf);
        if (!result.Succeeded)
        {
            Problem = Texts.VoucherNotBooked(result.Errors, _books.Year);
            return;
        }

        Clear();
        ShowNextNumber();
        _created(number);
    }

    /// <summary>
    /// The invoice as typed, checked and with its sums, or null after saying next to each field what is wrong. The dates
    /// and the rows' numbers are read first, and the rest is checked once they can be.
    /// </summary>
    private Invoice? TryPrepare()
    {
        Problem = null;
        ShowErrors([]);
        var invoiceDate = ReadDate(InvoiceDate, error => InvoiceDateError = error);
        var deliveryDate = ReadDate(DeliveryDate, error => DeliveryDateError = error);
        var rows = Rows.Select(row => row.ReadRow()).ToList();
        if (invoiceDate is not { } invoiced || deliveryDate is not { } delivered || rows.Contains(null))
        {
            return null;
        }

        var draft = new InvoiceDraft(
            invoiced,
            delivered,
            CustomerName.Trim(),
            CustomerAddress.ReplaceLineEndings("\n").Trim(),
            [.. rows.OfType<InvoiceRow>()],
            string.IsNullOrWhiteSpace(Note) ? null : Note.ReplaceLineEndings("\n").Trim());
        var result = Invoice.Prepare(draft, _books.Settings, _books.Year, VatRateTable.Finland);
        ShowErrors(result.Errors);
        return result.Invoice;
    }

    /// <summary>The date in a field, or null after saying next to the field that it is not a date.</summary>
    private static DateOnly? ReadDate(string text, Action<string?> showError)
    {
        DateOnly? date = DateText.TryParse(text, out var day) ? day : null;
        showError(date is null ? Strings.VoucherDateFormatError : null);
        return date;
    }

    /// <summary>The invoice as a PDF, or null after saying next to the buttons why it could not be written.</summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="number">The invoice's number, or null for a preview.</param>
    private byte[]? Write(Invoice invoice, int? number)
    {
        var result = InvoicePdf.Write(invoice, number, Texts.InvoicePdf);
        Problem = result.Error is { } error ? Texts.PdfError(error) : null;
        return result.File;
    }

    /// <summary>Shows each error next to the field or the row that it is about.</summary>
    private void ShowErrors(IReadOnlyList<InvoiceError> errors)
    {
        CustomerNameError = First(e => e.Kind == InvoiceErrorKind.MissingCustomerName);
        CustomerAddressError = First(e => e.Kind == InvoiceErrorKind.MissingCustomerAddress);
        InvoiceDateError = First(e => e.Kind == InvoiceErrorKind.InvoiceDateTooLate);
        DeliveryDateError = First(e => e.Kind is InvoiceErrorKind.DeliveryAfterInvoiceDate
            or InvoiceErrorKind.DeliveryDateOutsideFiscalYear
            or InvoiceErrorKind.NoVatRateForDate);
        RowsError = First(e => e.Kind == InvoiceErrorKind.NoRows);
        for (var i = 0; i < Rows.Count; i++)
        {
            var index = i;
            Rows[i].Error = First(e => e.RowIndex == index);
        }

        string? First(Func<InvoiceError, bool> isAbout) =>
            errors.Where(isAbout).Select(e => Texts.InvoiceError(e, _books.Year)).FirstOrDefault();
    }

    private void AddRow()
    {
        var row = new InvoiceRowForm(this);
        row.PropertyChanged += (_, _) => UpdateSums();
        Rows.Add(row);
    }

    /// <summary>
    /// Computes the sums of the rows at the rate of the delivery date, or none while a row or the date is not typed, and
    /// shows them when they changed. Typing a description, for one, leaves them as they are.
    /// </summary>
    private void UpdateSums()
    {
        var rows = Rows.Select(row => row.TypedRow).ToList();
        var sums = rows.Count > 0 && !rows.Contains(null) && DateText.TryParse(DeliveryDate, out var date)
            ? InvoiceSums.On(date, rows.OfType<InvoiceRow>(), VatRateTable.Finland)
            : null;
        if (sums != _sums)
        {
            _sums = sums;
            OnPropertyChanged(nameof(Sums));
            OnPropertyChanged(nameof(SumsHint));
        }
    }

    /// <summary>Says which number the next invoice gets, when invoices can be made.</summary>
    private void ShowNextNumber() =>
        NextNumberHint = IsReady ? Texts.Format(Strings.CreateInvoiceHint, _books.File.NextInvoiceNumber()) : null;

    /// <summary>
    /// Empties the form for the next invoice, with one empty row. The dates stay, since invoices are often made several
    /// on one day.
    /// </summary>
    private void Clear()
    {
        CustomerName = CustomerAddress = Note = "";
        Rows.Clear();
        AddRow();
        ShowErrors([]);
    }
}
