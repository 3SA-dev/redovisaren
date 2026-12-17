using Microsoft.Data.Sqlite;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

/// <summary>A folder for one test's files, removed afterwards. All data is made up (CLAUDE.md rule 28).</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "redovisaren-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

internal static class TestFiles
{
    public static BookkeepingFile CreateFile(TempFolder folder) => CreateFile(folder.File("bolaget" + BookkeepingFile.Extension));

    public static BookkeepingFile CreateFile(string path) => BookkeepingFile.Create(path, Settings(), Accounts(), Year2026());

    /// <summary>The kind of file error that <paramref name="action"/> throws.</summary>
    public static BookkeepingFileErrorKind ErrorKindOf(Action action) => Assert.Throws<BookkeepingFileException>(action).Kind;

    /// <summary>12,55 € of office supplies with VAT, paid privately.</summary>
    public static VoucherDraft PurchaseWithVat() =>
        SimpleEntryBuilder.Build(PurchaseEntry(12.55m), VatBooking, VatRateTable.Finland).Draft!;

    /// <summary>
    /// Books a voucher in 2026 with a made-up receipt as its underlag, for a test about something else than the
    /// documents. A voucher is only booked with its underlag (CLAUDE.md rule 8), and the receipt is the same document
    /// each time.
    /// </summary>
    public static BookingResult BookWithReceipt(this BookkeepingFile file, VoucherDraft draft) =>
        file.Book(Year2026(), draft, [file.AddAttachment("underlag.pdf", [42]).Attachment.Id]);

    /// <summary>
    /// Opens the file directly with SQLite, past all the program's checks. Like most SQLite tools it
    /// does not check foreign keys, so only the file's own triggers stand in the way.
    /// </summary>
    public static SqliteConnection RawConnection(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, ForeignKeys = false }.ToString());
        connection.Open();
        return connection;
    }

    /// <summary>Runs every statement and reports the first error, also one after a statement that returns rows.</summary>
    public static void RawExecute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.RunAll();
    }
}
