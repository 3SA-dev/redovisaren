using System.Collections.ObjectModel;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The documents (underlag) of a voucher, such as receipts: a row for each, and a button that attaches files from the
/// computer.
/// </summary>
public abstract class DocumentList : ObservableObject
{
    protected DocumentList(VoucherBooks books)
    {
        Books = books;
        AttachCommand = new RelayCommand(Attach);
    }

    public ObservableCollection<DocumentRow> Rows { get; } = [];

    /// <summary>A sentence under the heading, such as which files can be attached, or null.</summary>
    public string? Hint
    {
        get;
        protected set => SetProperty(ref field, value);
    }

    /// <summary>Why files were not attached, why a document could not be opened, or that a document is needed.</summary>
    public string? Error
    {
        get;
        protected set => SetProperty(ref field, value);
    }

    public ICommand AttachCommand { get; }

    protected VoucherBooks Books { get; }

    /// <summary>
    /// Attaches files, such as files that the owner chooses or drops on the page, and says under the list why any of them
    /// was not attached.
    /// </summary>
    public void AttachFiles(IReadOnlyList<string> paths) => Error = Texts.OnePerLine(DocumentIntake.StoreEach(Books.File, paths, Accept));

    /// <summary>Takes a document that the file has stored into the list. Returns why it was not taken, or null.</summary>
    protected abstract string? Accept(AddDocumentResult added);

    /// <summary>Why no file can be attached now, or null when one can.</summary>
    protected virtual string? RefusalBeforeChoosing() => null;

    /// <summary>A row whose button opens the document, and shows next to the list why it could not be opened.</summary>
    protected DocumentRow RowFor(DocumentInfo document, string? note, Action<DocumentRow>? remove) =>
        new(document, note, () => Error = DocumentViewer.Open(Books.File, document), remove);

    private void Attach()
    {
        Error = RefusalBeforeChoosing();
        if (Error is null)
        {
            AttachFiles(Books.Dialogs.ChooseDocuments(Strings.AttachDocumentDialogTitle));
        }
    }
}
