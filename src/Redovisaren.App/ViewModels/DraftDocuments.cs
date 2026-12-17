using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The documents of the voucher that the form makes. A chosen file is stored in the bookkeeping file at once, and
/// it is linked to the voucher when the voucher is booked. If the voucher is never booked, the file keeps the
/// document anyway, until the program can show the documents that wait for a voucher.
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

    /// <summary>Empties the list when the voucher is booked. The documents stay with the voucher.</summary>
    public void Clear()
    {
        Rows.Clear();
        Error = null;
    }

    protected override string? Accept(AddAttachmentResult added)
    {
        var document = added.Attachment;
        if (Rows.Any(row => row.Document.Id == document.Id))
        {
            return Strings.DocumentAlreadyAttached;
        }

        Rows.Add(RowFor(document, Texts.AlsoBelongsTo(document.Vouchers, Books.Year), row => Remove(row, added.AlreadyExisted)));
        return null;
    }

    private void Remove(DocumentRow row, bool alreadyExisted)
    {
        Rows.Remove(row);
        Error = null;

        // A document that this form stored, and that no voucher uses, goes away with its row. One that was in the
        // file before stays, because something else may need it.
        var id = row.Document.Id;
        if (!alreadyExisted && Books.File.FindAttachment(id) is { IsInInbox: true })
        {
            Books.File.RemoveFromInbox(id);
        }
    }
}
