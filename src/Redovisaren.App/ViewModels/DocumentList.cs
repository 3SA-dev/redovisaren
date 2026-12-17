using System.Collections.ObjectModel;
using System.Windows.Input;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>An attached document in a list: its file name, a note, and buttons that open it and remove it.</summary>
public sealed class DocumentRow
{
    /// <param name="document">The stored document.</param>
    /// <param name="note">Which other vouchers the document belongs to, or null.</param>
    /// <param name="open">Opens the document.</param>
    /// <param name="remove">Takes the row away, or null when the document stays.</param>
    public DocumentRow(AttachmentInfo document, string? note, Action open, Action<DocumentRow>? remove)
    {
        Document = document;
        Note = note;
        OpenCommand = new RelayCommand(open);
        RemoveCommand = remove is null ? null : new RelayCommand(() => remove(this));
    }

    public AttachmentInfo Document { get; }

    public string FileName => Document.FileName;

    public string? Note { get; }

    public ICommand OpenCommand { get; }

    /// <summary>Takes the document off the voucher that is being made. Null for a booked voucher, whose documents stay.</summary>
    public ICommand? RemoveCommand { get; }

    public bool CanRemove => RemoveCommand is not null;
}

/// <summary>
/// The documents (underlag) of a voucher, such as receipts: a row for each, and a button that attaches a file from
/// the computer.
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

    /// <summary>Why the last file was not attached, why a document could not be opened, or that a document is needed.</summary>
    public string? Error
    {
        get;
        protected set => SetProperty(ref field, value);
    }

    public ICommand AttachCommand { get; }

    protected VoucherBooks Books { get; }

    /// <summary>Takes a document that the file has stored into the list. Returns why it was not taken, or null.</summary>
    protected abstract string? Accept(AddAttachmentResult added);

    /// <summary>Why no file can be attached now, or null when one can.</summary>
    protected virtual string? RefusalBeforeChoosing() => null;

    /// <summary>A row whose button opens the document, and shows next to the list why it could not be opened.</summary>
    protected DocumentRow RowFor(AttachmentInfo document, string? note, Action<DocumentRow>? remove) =>
        new(document, note, () => Error = DocumentViewer.Open(Books.File, document), remove);

    private void Attach()
    {
        Error = RefusalBeforeChoosing();
        if (Error is not null || Books.Dialogs.ChooseDocument() is not { } path)
        {
            return;
        }

        try
        {
            Error = Accept(Books.File.AddAttachmentFrom(path));
        }
        catch (DocumentFileException e)
        {
            Error = Texts.DocumentFileError(e.Kind);
        }
    }
}
