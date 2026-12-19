using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.Storage;

/// <summary>
/// One company's books in one SQLite file: settings, accounts, fiscal years, vouchers and the
/// documents behind them. While a file is open no other program can open it.
/// </summary>
/// <remarks>
/// The file is the only copy of the books. Every method reads what it needs from the file, and
/// every change is checked by the core library's rules and then written in one transaction, so
/// nothing in memory can differ from the file. The file itself also refuses changes to booked
/// vouchers (see <see cref="Schema"/>).
/// <para>
/// An open file is used from one thread at a time. Slow work, such as a backup, may run on another
/// thread, but only while nothing else uses the file.
/// </para>
/// </remarks>
public sealed partial class BookkeepingFile : IDisposable
{
    /// <summary>The file name extension of bookkeeping files.</summary>
    public const string Extension = ".redovisaren";

    private readonly SqliteConnection _connection;

    private BookkeepingFile(string path, SqliteConnection connection)
    {
        Path = path;
        _connection = connection;
    }

    public string Path { get; }

    /// <summary>Creates a new bookkeeping file and opens it. Never overwrites an existing file.</summary>
    /// <exception cref="BookkeepingFileException">A file already exists at the path, or no file can be made there.</exception>
    /// <exception cref="ArgumentException">
    /// The settings break a rule. Check them first with <see cref="CompanySettingsValidator"/>.
    /// </exception>
    public static BookkeepingFile Create(string path, CompanySettings settings, IEnumerable<Account> accounts, FiscalYear firstYear)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(firstYear);

        var chart = new ChartOfAccounts(accounts);
        var errors = CompanySettingsValidator.Validate(settings, chart);
        if (errors.Count > 0)
        {
            throw new ArgumentException($"The settings cannot be used: {errors[0].Kind}.", nameof(settings));
        }

        return WriteNewFile(path, () => OpenWith(path, file =>
        {
            file.Lock();
            file.WriteNewBooks(settings, chart, firstYear);
        }));
    }

    /// <summary>Opens a bookkeeping file, reads the settings and checks every rule on the books in it.</summary>
    /// <remarks>
    /// A file from an older version of the program is upgraded to this version, and that version can no longer open
    /// it. A copy in a backup folder is refused, so that a copy that was opened by mistake never takes new bookings. Its
    /// name is that of a copy, so a later backup could remove it together with the bookings.
    /// </remarks>
    /// <exception cref="BookkeepingFileException">
    /// The file is missing, in use, write-protected, not a bookkeeping file, damaged, too new, breaks a rule or is a
    /// backup copy.
    /// </exception>
    public static BookkeepingFile Open(string path) => Opening(path, () =>
    {
        if (System.IO.Path.GetExtension(path).Equals(BackupFolder.Extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.BackupCopy, $"{path} is a backup copy, which is restored instead of opened.");
        }

        return OpenWith(path, file =>
        {
            // Checked first and with reads only, so that a SQLite file from another program keeps its journal mode.
            // Only books that follow every rule are upgraded.
            file.CheckFormat();
            file.Lock();
            file.CheckBooks();
            file.Upgrade();

            // A file made before files had ids and revisions gets them, in a change that gives it an id, since every
            // change gives the file a new revision. An id that the file already has stays.
            var id = file.ReadId();
            if (id is null || file.ReadRevision() is null)
            {
                file.Write(transaction => file.SetId(transaction, id ?? NewId()));
            }
        });
    });

    /// <summary>
    /// Reads what a copy of a bookkeeping file holds, without changing the copy. The copy has to be whole and follow
    /// every rule, as a file that is opened does.
    /// </summary>
    /// <exception cref="BookkeepingFileException">
    /// The copy is missing, in use, cannot be read, is not a bookkeeping file, is damaged, too new or breaks a rule.
    /// </exception>
    public static FileSummary ReadCopy(string path) => ReadWithoutChanging(path, copy =>
    {
        copy.CheckWhole();
        return copy.Summary();
    });

    /// <summary>The revision of a copy, read without changing it, or null when the copy cannot be read or has none.</summary>
    public static string? RevisionOf(string path)
    {
        try
        {
            return ReadWithoutChanging(path, copy =>
            {
                copy.CheckFormat();
                return copy.ReadRevision();
            });
        }
        catch (BookkeepingFileException)
        {
            return null;
        }
    }

    /// <summary>
    /// Makes a new bookkeeping file from a copy, after checking the copy as <see cref="ReadCopy"/> does, and opens
    /// it. The copy is only read, and no file is overwritten.
    /// </summary>
    /// <remarks>
    /// The new file gets an id of its own, so that its backups are kept apart from those of the file that the copy was
    /// made of, which may still be in use, also under the same name. A copy from an older version of the program gives
    /// a file of this version, as <see cref="Open"/> upgrades it.
    /// </remarks>
    /// <exception cref="BookkeepingFileException">
    /// The copy cannot be read or is not whole, or no file can be made at <paramref name="destinationPath"/>.
    /// </exception>
    public static BookkeepingFile Restore(string copyPath, string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ReadWithoutChanging(copyPath, copy =>
        {
            copy.CheckWhole();
            copy.CopyTo(destinationPath, restored => restored.Write(transaction => restored.SetId(transaction, NewId())));
            return true;
        });
        return Open(destinationPath);
    }

    /// <summary>
    /// A value that changes with every change to the file. A copy with the same revision as the file holds
    /// everything that the file holds.
    /// </summary>
    /// <remarks>
    /// Each revision is a new random value rather than a count, so that two files that went separate ways, such as
    /// a restored copy and the file it was copied from, never get the same revision for different books.
    /// </remarks>
    public string Revision() =>
        ReadRevision() ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no revision.");

    /// <summary>
    /// The file's id, which every copy of the file has too and which no booking or other change alters. A file that is
    /// restored from a copy gets an id of its own. The backup folder tells the copies of each file apart by the id, also
    /// when two files have the same name.
    /// </summary>
    public string Id() =>
        ReadId() ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no id.");

    /// <summary>What the file holds, in short.</summary>
    public FileSummary Summary()
    {
        var (voucherCount, latestDate) = Query(
            "SELECT count(*), max(date) FROM voucher",
            row => (row.GetInt32(0), row.IsDBNull(1) ? (DateOnly?)null : row.GetFieldValue<DateOnly>(1)))
            .Single();
        var documentCount = Query("SELECT count(*) FROM attachment", row => row.GetInt32(0)).Single();
        return new FileSummary(Settings().CompanyName, FiscalYears(), voucherCount, latestDate, documentCount, ReadRevision());
    }

    /// <summary>
    /// Writes a complete copy of the file to another path, without closing it. The copy is itself a
    /// bookkeeping file that can be opened.
    /// </summary>
    /// <exception cref="BookkeepingFileException">A file already exists at the path, or no file can be made there.</exception>
    public void BackupTo(string destinationPath) => CopyTo(destinationPath, change: _ => { });

    public void Dispose() => _connection.Dispose();
}
