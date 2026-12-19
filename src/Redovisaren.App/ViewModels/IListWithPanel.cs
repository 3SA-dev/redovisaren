using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A page of the books with a list and next to it a panel with the form for a new item, such as the vouchers and the
/// chart of accounts.
/// </summary>
public interface IListWithPanel
{
    /// <summary>
    /// Tells the page that the panel shows something that the owner did not choose in the list, such as the form for a
    /// new item, so that it can put the cursor there.
    /// </summary>
    event EventHandler? PanelShown;

    /// <summary>
    /// Tells the page the row of an item that the form just added, so that it can scroll to it. The row is not chosen,
    /// since the form stays for the next item, so the list does not scroll to it by itself.
    /// </summary>
    event EventHandler<object>? RowAdded;

    /// <summary>
    /// Shows the form for a new item in the panel. Ctrl+N does it anywhere in the books (see
    /// <see cref="BooksViewModel.NewCommand"/>).
    /// </summary>
    ICommand NewCommand { get; }
}
