using Microsoft.Data.Sqlite;
using Redovisaren.Core.Accounting;

namespace Redovisaren.Storage;

// The documents behind the vouchers, and the inbox of documents not yet booked.
public sealed partial class BookkeepingFile
{
    /// <summary>
    /// Links a document to a voucher that is already booked, for example a receipt found later. A
    /// voucher in a locked year gets no new documents (CLAUDE.md rule 9).
    /// </summary>
    /// <exception cref="ArgumentException">The voucher or the document is unknown, or the document already belongs to the voucher.</exception>
    /// <exception cref="InvalidOperationException">The fiscal year is locked.</exception>
    public void AttachToVoucher(FiscalYear year, int voucherNumber, long attachmentId)
    {
        var (yearId, ledger) = ReadBooks(year);
        if (ledger.FiscalYear.IsLocked)
        {
            throw new InvalidOperationException($"The fiscal year starting {ledger.FiscalYear.Start:yyyy-MM-dd} is locked.");
        }

        if (ledger.FindVoucher(voucherNumber) is null)
        {
            throw new ArgumentException($"There is no voucher {voucherNumber}.", nameof(voucherNumber));
        }

        if (RequireDocument(attachmentId, nameof(attachmentId)).BelongsTo(ledger.FiscalYear, voucherNumber))
        {
            throw new ArgumentException($"Document {attachmentId} already belongs to voucher {voucherNumber}.", nameof(attachmentId));
        }

        Write(transaction => LinkDocument(transaction, yearId, voucherNumber, attachmentId));
    }

    /// <summary>
    /// Stores a document in the inbox, if it is a PDF file or a JPEG or PNG image that is not empty and not too
    /// large. Exactly the same document is stored only once; then the existing one is returned, with the vouchers
    /// it belongs to.
    /// </summary>
    /// <param name="fileName">The name of the file the document comes from, whose extension gives its type.</param>
    /// <param name="data">The document's content.</param>
    /// <exception cref="DocumentFileException">The document cannot be attached.</exception>
    public AddAttachmentResult AddAttachment(string fileName, byte[] data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(data);
        var contentType = DocumentFiles.Check(fileName, data.Length);
        var sha256 = DocumentFiles.Fingerprint(data);
        var existing = DocumentWithHash(sha256);
        if (existing is not null)
        {
            return new AddAttachmentResult(existing, AlreadyExisted: true);
        }

        Write(transaction => Execute(
            transaction,
            "INSERT INTO attachment (file_name, content_type, sha256, added_at, data) VALUES ($name, $type, $sha, $now, $data)",
            ("$name", System.IO.Path.GetFileName(fileName)),
            ("$type", contentType),
            ("$sha", sha256),
            ("$now", DateTimeOffset.UtcNow),
            ("$data", data)));
        return new AddAttachmentResult(DocumentWithHash(sha256)!, AlreadyExisted: false);
    }

    /// <summary>Stores a file on the computer in the inbox, as <see cref="AddAttachment"/> does.</summary>
    /// <exception cref="DocumentFileException">The file cannot be read or attached.</exception>
    public AddAttachmentResult AddAttachmentFrom(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return AddAttachment(path, DocumentFiles.Read(path));
    }

    /// <summary>Documents that do not belong to any voucher yet, oldest first.</summary>
    public IReadOnlyList<AttachmentInfo> Inbox() => QueryAttachments("a.id NOT IN (SELECT attachment_id FROM voucher_attachment)");

    /// <summary>The documents of a booked voucher.</summary>
    public IReadOnlyList<AttachmentInfo> AttachmentsOf(FiscalYear year, int voucherNumber) =>
        QueryAttachments(
            "a.id IN (SELECT attachment_id FROM voucher_attachment WHERE fiscal_year_id = $year AND voucher_number = $number)",
            ("$year", StoredYear(year).Id),
            ("$number", voucherNumber));

    public AttachmentInfo? FindAttachment(long id) => QueryAttachments("a.id = $id", ("$id", id)).SingleOrDefault();

    /// <summary>The content of a stored document.</summary>
    public byte[] ReadAttachment(long id) =>
        Query("SELECT data FROM attachment WHERE id = $id", row => row.GetFieldValue<byte[]>(0), ("$id", id)).SingleOrDefault()
        ?? throw new ArgumentException($"There is no document {id}.", nameof(id));

    /// <summary>Removes a document from the inbox. A document that belongs to a voucher cannot be removed.</summary>
    /// <exception cref="ArgumentException">The document is unknown or belongs to a voucher.</exception>
    public void RemoveFromInbox(long id)
    {
        if (!RequireDocument(id, nameof(id)).IsInInbox)
        {
            throw new ArgumentException($"Document {id} belongs to a voucher.", nameof(id));
        }

        Write(transaction => Execute(transaction, "DELETE FROM attachment WHERE id = $id", ("$id", id)));
    }

    private AttachmentInfo? DocumentWithHash(string sha256) =>
        QueryAttachments("a.sha256 = $sha", ("$sha", sha256)).SingleOrDefault();

    /// <summary>The documents that meet a condition, oldest first, each with the vouchers it belongs to.</summary>
    /// <param name="condition">A condition on the documents, which the queries call <c>a</c>.</param>
    private List<AttachmentInfo> QueryAttachments(string condition, params (string Name, object? Value)[] parameters)
    {
        var vouchers = Query(
            $"""
            SELECT va.attachment_id, fy.start_date, va.voucher_number
            FROM voucher_attachment va
            JOIN fiscal_year fy ON fy.id = va.fiscal_year_id
            WHERE va.attachment_id IN (SELECT a.id FROM attachment a WHERE {condition})
            ORDER BY fy.start_date, va.voucher_number
            """,
            row => (DocumentId: row.GetInt64(0), Voucher: new VoucherReference(row.GetFieldValue<DateOnly>(1), row.GetInt32(2))),
            parameters)
            .ToLookup(link => link.DocumentId, link => link.Voucher);

        return Query(
            $"""
            SELECT a.id, a.file_name, a.content_type, a.sha256, length(a.data), a.added_at
            FROM attachment a
            WHERE {condition}
            ORDER BY a.id
            """,
            row => new AttachmentInfo(
                row.GetInt64(0),
                row.GetString(1),
                row.GetString(2),
                row.GetString(3),
                row.GetInt64(4),
                row.GetDateTimeOffset(5),
                [.. vouchers[row.GetInt64(0)]]),
            parameters);
    }

    private AttachmentInfo RequireDocument(long id, string parameterName) =>
        FindAttachment(id) ?? throw new ArgumentException($"There is no document {id}.", parameterName);

    private void LinkDocument(SqliteTransaction transaction, long yearId, int voucherNumber, long attachmentId) => Execute(
        transaction,
        "INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES ($year, $number, $id)",
        ("$year", yearId),
        ("$number", voucherNumber),
        ("$id", attachmentId));
}
