using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A page of the books with a list in number order, and next to it a panel that shows the form for a new item or the
/// item chosen in the list, such as the vouchers and the invoices. The form keeps what is typed in it while the panel
/// shows something else.
/// </summary>
/// <typeparam name="TRow">A row of the list.</typeparam>
public abstract class ListWithPanelViewModel<TRow> : ObservableObject, IListWithPanel
    where TRow : class
{
    private TRow? _selected;

    protected ListWithPanelViewModel() => NewCommand = new RelayCommand(ShowForm);

    /// <inheritdoc/>
    public event EventHandler? PanelShown;

    /// <inheritdoc/>
    public event EventHandler<object>? RowAdded;

    public IReadOnlyList<TRow> Rows
    {
        get;
        protected set => SetProperty(ref field, value);
    } = [];

    /// <summary>The row chosen in the list, or null while none is.</summary>
    public TRow? Selected
    {
        get => _selected;
        set
        {
            // The list loses its choice when it is read again, or with Ctrl and a click; the panel stays then.
            if (SetProperty(ref _selected, value) && value is not null)
            {
                Panel = DetailsOf(value, status: null);
            }
        }
    }

    /// <summary>What the panel next to the list shows: the form for a new item until something else is shown.</summary>
    public object Panel
    {
        get => field ?? Form;
        private set => SetProperty(ref field, value);
    }

    public ICommand NewCommand { get; }

    /// <summary>The form for a new item.</summary>
    protected abstract object Form { get; }

    /// <summary>What the panel shows for a row of the list.</summary>
    /// <param name="row">The row.</param>
    /// <param name="status">A sentence that says what was just done with the item, such as that it was booked, or null.</param>
    protected abstract object DetailsOf(TRow row, string? status);

    /// <summary>Shows the form for a new item. What was typed in it before is still there.</summary>
    protected void ShowForm()
    {
        Selected = null;
        ShowInPanel(Form);
    }

    /// <summary>Shows something in the panel that the owner did not choose in the list, and lets the page move the cursor there.</summary>
    protected void ShowInPanel(object panel)
    {
        Panel = panel;
        PanelShown?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Chooses a row in the list, and shows its item with a sentence that says what was just done with it.</summary>
    protected void Choose(TRow row, string status)
    {
        // The choice is set past the setter, which would first show the item without the sentence.
        SetProperty(ref _selected, row, nameof(Selected));
        ShowInPanel(DetailsOf(row, status));
    }

    /// <summary>Lets the page scroll to the row of an item that the form just added, which is not chosen since the form stays.</summary>
    protected void ScrollTo(TRow row) => RowAdded?.Invoke(this, row);
}
