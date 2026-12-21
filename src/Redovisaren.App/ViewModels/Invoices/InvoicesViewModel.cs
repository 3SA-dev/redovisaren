using System.Windows.Input;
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
/// The invoices (fakturor): the list in number order, and next to it a panel with the form for a new invoice or the
/// invoice chosen in the list.
/// </summary>
public sealed class InvoicesViewModel : ObservableObject, IListWithPanel, IFormPage
{
    private readonly VoucherBooks _books;
    private readonly InvoiceForm _form;
    private InvoiceListRow? _selected;

    public InvoicesViewModel(BookkeepingFile file, IFileDialogs dialogs)
    {
        _books = new VoucherBooks(file, dialogs);
        _form = new InvoiceForm(_books, ShowCreated);
        Panel = _form;
        Reload();
        NewCommand = new RelayCommand(ShowForm);
    }

    /// <inheritdoc/>
    public event EventHandler? PanelShown;

    /// <inheritdoc/>
    /// <remarks>Never raised: a made invoice is chosen in the list, which scrolls to it by itself.</remarks>
    public event EventHandler<object>? RowAdded
    {
        add { }
        remove { }
    }

    public IReadOnlyList<InvoiceListRow> Rows
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>The invoice chosen in the list, or null while none is.</summary>
    public InvoiceListRow? Selected
    {
        get => _selected;
        set
        {
            // The list loses its choice when it is read again, or with Ctrl and a click; the panel stays then.
            if (SetProperty(ref _selected, value) && value is not null)
            {
                Panel = new InvoiceDetails(_books, value.Invoice, status: null);
            }
        }
    }

    /// <summary>What the panel next to the list shows: the <see cref="InvoiceForm"/> or the <see cref="InvoiceDetails"/> of the chosen invoice.</summary>
    public object Panel
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand NewCommand { get; }

    /// <summary>Whether the form for a new invoice has something in it, also while the panel shows a made invoice.</summary>
    public bool HasUnsavedChanges => _form.HasUnsavedChanges;

    /// <summary>Reads the invoices from the file again, after one is made.</summary>
    private void Reload() => Rows = [.. _books.File.Invoices().Select(invoice => new InvoiceListRow(invoice))];

    /// <summary>Shows the form for a new invoice. What was typed in it before is still there.</summary>
    private void ShowForm()
    {
        Selected = null;
        ShowInPanel(_form);
    }

    /// <summary>Shows something in the panel that the owner did not choose in the list, and lets the page move the cursor there.</summary>
    private void ShowInPanel(object panel)
    {
        Panel = panel;
        PanelShown?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Chooses an invoice that the form just made in the list, and shows it with a sentence that says it was made, so
    /// that the owner can show its PDF or save a copy of it at once.
    /// </summary>
    private void ShowCreated(int number)
    {
        Reload();
        var row = Rows.Single(row => row.Number == number);

        // The choice is set past the setter, which would first show the invoice without the sentence.
        SetProperty(ref _selected, row, nameof(Selected));
        var status = Texts.SavedNow(Strings.InvoiceCreated, number, row.Invoice.Voucher.Number);
        ShowInPanel(new InvoiceDetails(_books, row.Invoice, status));
    }
}
