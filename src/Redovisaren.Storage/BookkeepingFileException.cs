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

    /// <summary>The books in the file break a bookkeeping rule, for example a voucher that does not balance.</summary>
    InvalidBooks,
}

public sealed class BookkeepingFileException : Exception
{
    public BookkeepingFileException()
    {
    }

    public BookkeepingFileException(string message)
        : base(message)
    {
    }

    public BookkeepingFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public BookkeepingFileException(BookkeepingFileErrorKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    public BookkeepingFileErrorKind Kind { get; }
}
