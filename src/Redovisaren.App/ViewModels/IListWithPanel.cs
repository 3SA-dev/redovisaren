using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A page of the books with a list and next to it a panel with the form for a new item, such as the vouchers and the
/// chart of accounts.
/// </summary>
public interface IListWithPanel
{
    /// <summary>
    /// Shows the form for a new item in the panel. Ctrl+N does it anywhere in the books (see
    /// <see cref="BooksViewModel.NewCommand"/>).
    /// </summary>
    ICommand NewCommand { get; }
}
