using Microsoft.Data.Sqlite;

namespace Redovisaren.Storage;

// Making, opening and copying files, and turning SQLite's errors into the errors the program shows.
public sealed partial class BookkeepingFile
{
    // SQLite's primary result codes, from https://sqlite.org/rescode.html.
    private const int SqlitePermission = 3;
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteReadOnly = 8;
    private const int SqliteIoError = 10;
    private const int SqliteFull = 13;
    private const int SqliteCantOpen = 14;

    /// <summary>
    /// Makes a new file where nothing is and lets <paramref name="write"/> write it. A file that is
    /// already there, or that appears after the path was chosen, is never overwritten. If writing
    /// fails, the half-made file is removed if it can be, and the error that made writing fail is the
    /// one reported, a problem with the drive as such.
    /// </summary>
    /// <param name="write">Writes the file, and closes what it opened if it fails.</param>
    private static T WriteNewFile<T>(string path, Func<T> write)
    {
        ClaimNewFile(path);
        try
        {
            return write();
        }
        catch (SqliteException e) when (FileErrorKind(e) is { } kind)
        {
            Files.TryDelete(path);
            throw new BookkeepingFileException(kind, $"{path} could not be written.", e);
        }
        catch
        {
            Files.TryDelete(path);
            throw;
        }
    }

    /// <inheritdoc cref="WriteNewFile{T}"/>
    private static void WriteNewFile(string path, Action write) => WriteNewFile<object?>(path, () =>
    {
        write();
        return null;
    });

    /// <summary>Makes an empty file, so that nothing else can appear at the path while it is written.</summary>
    private static void ClaimNewFile(string path)
    {
        try
        {
            File.Open(path, FileMode.CreateNew).Dispose();
        }
        catch (IOException) when (File.Exists(path))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.AlreadyExists, $"A file already exists at {path}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NoAccess, $"No file can be made at {path}.", e);
        }
    }

    /// <summary>
    /// Writes a complete copy of the file to another path, without closing the file, and lets <paramref name="change"/>
    /// change the copy before the copy is closed. If anything fails, the half-made copy is removed if it can be.
    /// </summary>
    private void CopyTo(string destinationPath, Action<BookkeepingFile> change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        WriteNewFile(destinationPath, () =>
        {
            using var destination = new BookkeepingFile(destinationPath, Connect(destinationPath, SqliteOpenMode.ReadWrite));
            _connection.BackupDatabase(destination._connection);
            change(destination);
        });
    }

    /// <summary>Opens the file at a path and prepares it; if preparing fails, the file is closed again.</summary>
    private static BookkeepingFile ConnectAndPrepare(string path, Action<BookkeepingFile> prepare)
    {
        var file = new BookkeepingFile(path, Connect(path, SqliteOpenMode.ReadWrite));
        try
        {
            prepare(file);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>Opens a file for reading only, so that nothing can change it, lets <paramref name="read"/> read it and closes it.</summary>
    private static T ReadWithoutChanging<T>(string path, Func<BookkeepingFile, T> read) => OpenExisting(path, () =>
    {
        using var file = new BookkeepingFile(path, Connect(path, SqliteOpenMode.ReadOnly));
        return read(file);
    });

    /// <inheritdoc cref="ReadWithoutChanging{T}"/>
    private static void ReadWithoutChanging(string path, Action<BookkeepingFile> read) => ReadWithoutChanging<object?>(path, file =>
    {
        read(file);
        return null;
    });

    /// <summary>
    /// Opens a file that exists with <paramref name="open"/>, and turns what SQLite or the core library says about
    /// the file into a <see cref="BookkeepingFileException"/>.
    /// </summary>
    private static T OpenExisting<T>(string path, Func<T> open)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotFound, $"There is no file at {path}.");
        }

        try
        {
            return open();
        }
        catch (SqliteException e) when (FileErrorKind(e) is { } kind)
        {
            throw new BookkeepingFileException(kind, $"{path} cannot be opened.", e);
        }
        catch (Exception e) when (e is SqliteException || IsUnreadable(e))
        {
            // Any other SQLite error: not a SQLite file, a damaged one, or one without a bookkeeping file's
            // tables. Or values that can each be read but not built into books, such as amounts too large
            // to add up, which only a file changed by another program can have.
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{path} is not a bookkeeping file, or it is damaged.", e);
        }
    }

    /// <summary>
    /// What a SQLite error says about the file itself, or null when it is not about the file.
    /// Writing a backup can give an extended result code (526 on Windows when a folder is where
    /// SQLite needs a file), so only its lowest byte, the primary code, is compared.
    /// </summary>
    private static BookkeepingFileErrorKind? FileErrorKind(SqliteException e) => (e.SqliteErrorCode & 0xFF) switch
    {
        SqliteBusy or SqliteLocked => BookkeepingFileErrorKind.InUse,
        SqlitePermission or SqliteReadOnly or SqliteIoError or SqliteFull or SqliteCantOpen => BookkeepingFileErrorKind.NoAccess,
        _ => null,
    };

    /// <summary>Opens a file that exists. SQLite reads an empty file as a new, empty database.</summary>
    private static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            ForeignKeys = true,
            DefaultTimeout = 2,
        }.ToString());
        connection.Open();
        return connection;
    }

    /// <summary>
    /// Takes the file's lock, which the connection keeps until it is closed, so that no other program
    /// can read or change the file in the meantime.
    /// </summary>
    private void Lock()
    {
        // The change that is rolled back checks that the file can be written, and its folder too, where
        // SQLite keeps the journal. Otherwise a write-protected file would open for reading only, and
        // SQLite would say so only at the first booking.
        Execute(
            transaction: null,
            $"""
            PRAGMA locking_mode = EXCLUSIVE;
            PRAGMA journal_mode = DELETE;
            PRAGMA synchronous = FULL;
            BEGIN EXCLUSIVE;
            PRAGMA user_version = {Schema.Version};
            ROLLBACK;
            """);
    }
}
