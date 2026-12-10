namespace Redovisaren.Storage;

/// <summary>Why a bookkeeping file cannot be created or opened. The user interface shows Swedish text.</summary>
public enum BookkeepingFileErrorKind
{
    /// <summary>There is no file at the path.</summary>
    NotFound,

    /// <summary>A file already exists at the path, and creating would overwrite it.</summary>
    AlreadyExists,

    /// <summary>The file is not a bookkeeping file, or it is damaged.</summary>
    NotABookkeepingFile,

    /// <summary>The file was written by a newer version of the program.</summary>
    NewerVersion,

    /// <summary>The file is open in another window or program.</summary>
    InUse,

    /// <summary>
    /// The program cannot both read and write the file: it is write-protected, access to it is
    /// denied, or the drive it is on cannot be read or is full.
    /// </summary>
    NoAccess,

    /// <summary>
    /// The books in the file break a bookkeeping rule, for example a voucher that does not balance.
    /// The inner exception is an <see cref="Core.Accounting.InvalidBooksException"/> that says which
    /// voucher, or the opening balances, and which rule.
    /// </summary>
    InvalidBooks,
}

public sealed class BookkeepingFileException : Exception
{
    public BookkeepingFileException(BookkeepingFileErrorKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    public BookkeepingFileErrorKind Kind { get; }
}
