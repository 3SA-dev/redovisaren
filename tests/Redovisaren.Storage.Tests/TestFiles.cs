using Microsoft.Data.Sqlite;
using Redovisaren.Core.Accounting;
using static Redovisaren.Tests.Booking;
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

    /// <summary>Creates a file, lets the test write to it, closes it and returns its path.</summary>
    public static string CreateAndClose(TempFolder folder, Action<BookkeepingFile> write)
    {
        using var file = CreateFile(folder);
        write(file);
        return file.Path;
    }

    /// <summary>Creates a file with only what a new file has, closes it and returns its path.</summary>
    public static string CreateAndClose(TempFolder folder) => CreateAndClose(folder, _ => { });

    /// <summary>The kind of file error that <paramref name="action"/> throws.</summary>
    public static BookkeepingFileErrorKind ErrorKindOf(Action action) => Assert.Throws<BookkeepingFileException>(action).Kind;

    /// <summary>A voucher that does not balance: 1,00 € in debit and 0,99 € in credit.</summary>
    public static VoucherDraft Unbalanced() => new(new(2026, 3, 1), "Obalans", [Line(OfficeSupplies, 1.00m), Line(OwnerLoan, -0.99m)]);

    /// <summary>12,55 € of office supplies with VAT, paid privately.</summary>
    public static VoucherDraft PurchaseWithVat() => Build(PurchaseEntry(12.55m));

    /// <summary>
    /// Books a voucher in 2026 with a made-up receipt, for a test about something else than the documents, and fails the
    /// test with the reason if the program refuses it. Every call links the same document.
    /// </summary>
    public static Voucher BookWithReceipt(this BookkeepingFile file, VoucherDraft draft) => Booked(file.TryBookWithReceipt(draft));

    /// <summary>Tries to book a voucher in 2026 with a made-up receipt, as <see cref="BookWithReceipt"/> does.</summary>
    public static BookingResult TryBookWithReceipt(this BookkeepingFile file, VoucherDraft draft) =>
        file.Book(Year2026(), draft, [file.AddDocument("underlag.pdf", [42]).Document.Id]);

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

    /// <summary>The version of a closed file's tables, read directly with SQLite.</summary>
    public static long VersionOf(string path) => (long)RawScalar(path, "PRAGMA user_version")!;

    /// <summary>The first value that a query gives, read directly with SQLite from a closed file.</summary>
    public static object? RawScalar(string path, string sql)
    {
        using var connection = RawConnection(path);
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    /// <summary>Runs every statement and reports the first error, also one after a statement that returns rows.</summary>
    public static void RawExecute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.RunAll();
    }

    /// <summary>Runs every statement directly with SQLite on a closed file, as <see cref="RawExecute(SqliteConnection, string)"/> does.</summary>
    public static void RawExecute(string path, string sql)
    {
        using var connection = RawConnection(path);
        RawExecute(connection, sql);
    }

    /// <summary>
    /// Checks that the file's own rule refuses <paramref name="sql"/>, run directly with SQLite. The message tells the
    /// rules apart, so that a statement refused by another rule than the one meant does not pass.
    /// </summary>
    public static void AssertFileRefuses(SqliteConnection connection, string sql, string rule)
    {
        var refusal = Assert.Throws<SqliteException>(() => RawExecute(connection, sql));
        Assert.Contains(rule, refusal.Message, StringComparison.Ordinal);
    }
}
