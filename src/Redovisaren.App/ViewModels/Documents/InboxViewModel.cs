using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The inbox: the documents that wait for a voucher, such as receipts that the owner drops on the window, and those
/// that were attached to a voucher that was never booked. Each can be made into a voucher on the vouchers page, or
/// removed when it is not to be booked.
/// </summary>
public sealed class InboxViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private readonly Action<DocumentInfo> _book;

    /// <param name="book">Opens the form for a new voucher with a document attached.</param>
    public InboxViewModel(BookkeepingFile file, IFileDialogs dialogs, Action<DocumentInfo> book)
    {
        _file = file;
        _book = book;
        Rows = ReadRows();
        AddCommand = new RelayCommand(() => Add(dialogs.ChooseDocuments(Strings.AddToInboxDialogTitle)));
    }

    /// <summary>The documents in the inbox, oldest first.</summary>
    public IReadOnlyList<DocumentRow> Rows
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(EmptyNote));
            }
        }
    }

    /// <summary>A sentence instead of the rows when the inbox is empty, or null.</summary>
    public string? EmptyNote => Rows.Count == 0 ? Strings.InboxEmpty : null;

    /// <summary>How many files the last addition stored, or which document was removed.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Why files of the last addition were not added, a line for each file, or why a document could not be opened.</summary>
    public string? Error
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand AddCommand { get; }

    /// <summary>Stores files in the inbox, such as receipts that the owner drops on the window, and says what became of them.</summary>
    public void Add(IReadOnlyList<string> paths)
    {
        var (added, refusals) = DocumentIntake.AddToInbox(_file, paths);
        ShowChange(added, refusals);
    }

    private void Remove(DocumentRow row)
    {
        _file.RemoveFromInbox(row.Document.Id);
        ShowChange(Texts.Format(Strings.InboxDocumentRemoved, row.FileName), error: null);
    }

    /// <summary>Reads the inbox again after a change, and says what the change did.</summary>
    private void ShowChange(string? status, string? error)
    {
        Rows = ReadRows();
        Status = status;
        Error = error;
    }

    private List<DocumentRow> ReadRows() => [.. _file.Inbox().Select(RowFor)];

    private DocumentRow RowFor(DocumentInfo document) => new(
        document,
        Texts.Format(Strings.InboxAddedAt, Texts.DateAndTime(document.AddedAt.LocalDateTime)),
        open: () => Error = DocumentViewer.Open(_file, document),
        remove: Remove,
        book: () => _book(document));
}
