using Redovisaren.Core.Accounting;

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
    /// <see cref="BookkeepingFileException.BrokenRule"/> says which voucher, or the opening balances,
    /// and which rule.
    /// </summary>
    InvalidBooks,

    /// <summary>
    /// The file is a copy in a backup folder (<see cref="BackupFolder.Extension"/>), which is restored as a new
    /// bookkeeping file instead of being opened.
    /// </summary>
    BackupCopy,
}

public sealed class BookkeepingFileException : Exception
{
    public BookkeepingFileException(BookkeepingFileErrorKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    /// <summary>The books in the file break a bookkeeping rule (<see cref="BookkeepingFileErrorKind.InvalidBooks"/>).</summary>
    public BookkeepingFileException(string message, InvalidBooksException brokenRule)
        : this(BookkeepingFileErrorKind.InvalidBooks, message, brokenRule)
    {
        BrokenRule = brokenRule;
    }

    public BookkeepingFileErrorKind Kind { get; }

    /// <summary>For <see cref="BookkeepingFileErrorKind.InvalidBooks"/>: which voucher, or the opening balances, break which rule.</summary>
    public InvalidBooksException? BrokenRule { get; }
}
