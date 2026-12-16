using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The documents of a booked voucher. A document found later can be attached while the fiscal year is open, but
/// none can be taken away, so that the voucher keeps its documents (CLAUDE.md rule 8).
/// </summary>
public sealed class BookedDocuments : DocumentList
{
    private readonly int _number;

    /// <param name="books">Where the voucher is booked.</param>
    /// <param name="number">The voucher's number.</param>
    public BookedDocuments(VoucherBooks books, int number)
        : base(books)
    {
        _number = number;
        ShowRows();
    }

    protected override string? RefusalBeforeChoosing() => Books.Year.IsLocked ? Strings.VoucherFiscalYearLocked : null;

    protected override string? Accept(AddAttachmentResult added)
    {
        var document = added.Attachment;
        if (document.Vouchers.Contains(new VoucherReference(Books.Year.Start, _number)))
        {
            return Strings.DocumentAlreadyAttached;
        }

        Books.File.AttachToVoucher(Books.Year, _number, document.Id);
        ShowRows();
        return null;
    }

    private void ShowRows()
    {
        Rows.Clear();
        foreach (var document in Books.File.AttachmentsOf(Books.Year, _number))
        {
            Rows.Add(RowFor(document, Texts.AlsoBelongsTo(document.Vouchers, Books.Year, except: _number), remove: null));
        }

        Hint = Rows.Count == 0 ? Strings.NoDocuments : null;
    }
}
