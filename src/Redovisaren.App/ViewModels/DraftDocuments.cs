using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The documents of the voucher that the form makes. A chosen or dropped file is stored in the bookkeeping file at
/// once, and it is linked to the voucher when the voucher is booked. Until then the document waits in the inbox, also
/// when its row is taken away or the voucher is never booked, and only the inbox removes it from the file.
/// </summary>
public sealed class DraftDocuments : DocumentList
{
    public DraftDocuments(VoucherBooks books)
        : base(books) => Hint = Strings.DocumentsHint;

    /// <summary>The documents to link to the voucher when it is booked.</summary>
    public IReadOnlyList<long> Ids => [.. Rows.Select(row => row.Document.Id)];

    /// <summary>
    /// Whether at least one document is attached. If none is, says so under the list. Every voucher is linked to its
    /// underlag (CLAUDE.md rule 8), and the bookkeeping file refuses a voucher without one, so the form asks first.
    /// </summary>
    public bool RequireOne()
    {
        Error = Rows.Count > 0 ? null : Strings.DocumentRequired;
        return Error is null;
    }

    /// <summary>Attaches files that the owner drops on the page, and says under the list why any of them was not attached.</summary>
    public void AttachFiles(IReadOnlyList<string> paths) => Error = Texts.Lines(DocumentIntake.StoreEach(Books.File, paths, Accept));

    /// <summary>Attaches a document that the file already has, such as one from the inbox.</summary>
    public void AttachStored(AttachmentInfo document) => Error = Add(document);

    /// <summary>Empties the list when the voucher is booked. The documents stay with the voucher.</summary>
    public void Clear()
    {
        Rows.Clear();
        Error = null;
    }

    protected override string? Accept(AddAttachmentResult added) => Add(added.Attachment);

    /// <summary>Takes a document into the list. Returns why it was not taken, or null.</summary>
    private string? Add(AttachmentInfo document)
    {
        if (Rows.Any(row => row.Document.Id == document.Id))
        {
            return Strings.DocumentAlreadyAttached;
        }

        Rows.Add(RowFor(document, Texts.AlsoBelongsTo(document.Vouchers, Books.Year), Remove));
        return null;
    }

    /// <summary>
    /// Takes a document off the voucher. It stays in the bookkeeping file and waits in the inbox, since the program
    /// cannot know whether something else needs it: the owner may have dropped the same file elsewhere and been told
    /// that it is in the inbox.
    /// </summary>
    private void Remove(DocumentRow row)
    {
        Rows.Remove(row);
        Error = null;
    }
}
