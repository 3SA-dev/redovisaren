using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>An invoice in the list, with its date and amount as the program shows them. The amount has no euro sign, as in the reports.</summary>
public sealed class InvoiceListRow(InvoiceInfo invoice)
{
    public InvoiceInfo Invoice { get; } = invoice;

    public int Number => Invoice.Number;

    public string Date => DateText.Format(Invoice.InvoiceDate);

    public string Customer => Invoice.CustomerName;

    public string Amount => Invoice.Total.ToString();
}

/// <summary>
/// The invoices (fakturor): the list in number order, and next to it a panel with the <see cref="InvoiceForm"/> for a
/// new invoice or the <see cref="InvoiceDetails"/> of the invoice chosen in the list.
/// </summary>
public sealed class InvoicesViewModel : ListWithPanelViewModel<InvoiceListRow>, IFormPage
{
    private readonly VoucherBooks _books;
    private readonly InvoiceForm _form;

    public InvoicesViewModel(BookkeepingFile file, IFileDialogs dialogs)
    {
        _books = new VoucherBooks(file, dialogs);
        _form = new InvoiceForm(_books, ShowCreated);
        Reload();
    }

    /// <summary>Whether the form for a new invoice has something in it, also while the panel shows a made invoice.</summary>
    public bool HasUnsavedChanges => _form.HasUnsavedChanges;

    protected override object Form => _form;

    protected override object DetailsOf(InvoiceListRow row, string? status) => new InvoiceDetails(_books, row.Invoice, status);

    /// <summary>Reads the invoices from the file again, after one is made.</summary>
    private void Reload() => Rows = [.. _books.File.Invoices().Select(invoice => new InvoiceListRow(invoice))];

    /// <summary>
    /// Chooses an invoice that the form just made in the list, and shows it with a sentence that says it was made, so
    /// that the owner can show its PDF or save a copy of it at once. The list scrolls to the chosen row by itself.
    /// </summary>
    private void ShowCreated(int number)
    {
        Reload();
        var row = Rows.Single(row => row.Number == number);
        Choose(row, Texts.SavedNow(Strings.InvoiceCreated, number, row.Invoice.Voucher.Number));
    }
}
