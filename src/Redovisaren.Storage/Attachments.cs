using Redovisaren.Core.Accounting;

namespace Redovisaren.Storage;

/// <summary>Points to a booked voucher: the fiscal year, by its start date, and the voucher number.</summary>
public sealed record VoucherReference(DateOnly FiscalYearStart, int Number);

/// <summary>A stored document such as a receipt, an invoice or a bank statement.</summary>
/// <param name="Id">The document's id in the file.</param>
/// <param name="FileName">The name of the file it came from.</param>
/// <param name="ContentType">For example "image/jpeg" or "application/pdf".</param>
/// <param name="Sha256">A fingerprint of the content, used to notice the same document twice.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="AddedAt">When it was added.</param>
/// <param name="Vouchers">The vouchers it belongs to, oldest first. Empty while it waits in the inbox.</param>
public sealed record AttachmentInfo(
    long Id,
    string FileName,
    string ContentType,
    string Sha256,
    long Size,
    DateTimeOffset AddedAt,
    IReadOnlyList<VoucherReference> Vouchers)
{
    /// <summary>Whether the document waits in the inbox, because no voucher uses it yet.</summary>
    public bool IsInInbox => Vouchers.Count == 0;

    /// <summary>Whether the document belongs to a voucher in a fiscal year.</summary>
    public bool BelongsTo(FiscalYear year, int voucherNumber) => Vouchers.Contains(new VoucherReference(year.Start, voucherNumber));
}

/// <param name="Attachment">The stored document.</param>
/// <param name="AlreadyExisted">True when exactly the same document was already in the file; nothing new was stored.</param>
public sealed record AddAttachmentResult(AttachmentInfo Attachment, bool AlreadyExisted);
