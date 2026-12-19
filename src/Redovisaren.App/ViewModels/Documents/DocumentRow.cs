using System.Windows.Input;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A document in a list: its file name, a note, and buttons that open it, remove it and, in the inbox, make a voucher
/// of it.
/// </summary>
public sealed class DocumentRow
{
    /// <param name="document">The stored document.</param>
    /// <param name="note">A sentence about the document, such as which other vouchers it belongs to, or null.</param>
    /// <param name="open">Opens the document.</param>
    /// <param name="remove">Takes the row away, or null when the document stays.</param>
    /// <param name="book">Opens the form for a new voucher with the document attached, or null outside the inbox.</param>
    public DocumentRow(AttachmentInfo document, string? note, Action open, Action<DocumentRow>? remove, Action? book = null)
    {
        Document = document;
        Note = note;
        OpenCommand = new RelayCommand(open);
        RemoveCommand = remove is null ? null : new RelayCommand(() => remove(this));
        BookCommand = book is null ? null : new RelayCommand(book);
    }

    public AttachmentInfo Document { get; }

    public string FileName => Document.FileName;

    public string? Note { get; }

    public ICommand OpenCommand { get; }

    /// <summary>
    /// Takes the document off the voucher that is being made, or out of the inbox. Null for a booked voucher, whose
    /// documents stay.
    /// </summary>
    public ICommand? RemoveCommand { get; }

    public bool CanRemove => RemoveCommand is not null;

    /// <summary>Makes a voucher of a document in the inbox. Null elsewhere.</summary>
    public ICommand? BookCommand { get; }

    public bool CanBook => BookCommand is not null;
}
