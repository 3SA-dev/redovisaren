using System.Globalization;

namespace Redovisaren.Storage;

/// <summary>A copy of a bookkeeping file in a backup folder.</summary>
/// <param name="Path">Where the copy is.</param>
/// <param name="TakenAt">When the copy was made, in the computer's own time, as the copy's name says.</param>
public sealed record BackupCopy(string Path, DateTime TakenAt);

/// <summary>Why a backup could not be made. The user interface shows Swedish text.</summary>
public enum BackupErrorKind
{
    /// <summary>The folder does not exist, for example on a USB stick that is not plugged in.</summary>
    FolderNotFound,

    /// <summary>
    /// The folder cannot be read, or the copy cannot be written in it, for example on a drive that is full or
    /// write-protected.
    /// </summary>
    NoAccess,

    /// <summary>The copy was written, but it was not whole when it was read back, so it was removed.</summary>
    CopyNotWhole,
}

public sealed class BackupException(BackupErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public BackupErrorKind Kind { get; } = kind;
}

/// <summary>
/// A folder with copies of bookkeeping files, for example on a USB stick. Each copy is a whole bookkeeping file, named
/// after the file, the time the copy was made and the file's id, as in "Bolaget Ab 2026-12-18 16.45.00 3f9a1c2e", and
/// the newest <see cref="CopiesKept"/> copies of each file are kept.
/// </summary>
/// <remarks>
/// The copies of a file are told apart from those of other files by the file's id, not by its name. Two files with the
/// same name, such as a restored copy in another folder and the file that it was copied from, never share copies, and
/// a file that is renamed keeps its copies.
/// </remarks>
public sealed class BackupFolder
{
    /// <summary>
    /// The extension of the copies. It differs from a bookkeeping file's, so that a copy is not opened by mistake
    /// instead of the file: only a restore makes a bookkeeping file of it again.
    /// </summary>
    public const string Extension = ".redovisaren-backup";

    public const int CopiesKept = 30;

    /// <summary>The time in a copy's name. It sorts in time order, and has no colon, which Windows does not allow in a name.</summary>
    private const string TimeFormat = "yyyy-MM-dd HH.mm.ss";

    public BackupFolder(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
    }

    public string Path { get; }

    /// <summary>The copies of a bookkeeping file in the folder, newest first.</summary>
    /// <exception cref="BackupException">The folder does not exist or cannot be read.</exception>
    public IReadOnlyList<BackupCopy> CopiesOf(BookkeepingFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var id = file.Id();
        var copies = new List<BackupCopy>();
        foreach (var path in FilesWithTheExtension())
        {
            // Ids are compared as Windows compares names, without regard to case.
            if (ReadName(path) is { } name && name.FileId.Equals(id, StringComparison.OrdinalIgnoreCase))
            {
                copies.Add(new BackupCopy(path, name.TakenAt));
            }
        }

        return [.. copies.OrderByDescending(copy => copy.TakenAt)];
    }

    /// <summary>
    /// When a copy was made: the time in its name, or when it was last written if its name has none, for example
    /// after it was renamed.
    /// </summary>
    /// <param name="copyPath">A copy, in this folder or in any other.</param>
    public static DateTime TakenAt(string copyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(copyPath);
        return ReadName(copyPath)?.TakenAt ?? File.GetLastWriteTime(copyPath);
    }

    /// <summary>Whether the newest copy of a bookkeeping file holds everything that the file holds now.</summary>
    /// <exception cref="BackupException">The folder does not exist or cannot be read.</exception>
    public bool HasCopyOf(BookkeepingFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return CopiesOf(file) is [var newest, ..] && BookkeepingFile.RevisionOf(newest.Path) == file.Revision();
    }

    /// <summary>
    /// Copies a bookkeeping file into the folder, unless the newest copy already holds everything that the file holds.
    /// The copy is read back to check that it is whole, and then the copies of the file beyond the newest
    /// <see cref="CopiesKept"/> are removed. Reading the whole copy back can take some seconds on a slow USB stick.
    /// </summary>
    /// <remarks>
    /// Without the first check, closing the file again and again without a change would fill the folder with the
    /// same books and remove the older copies that hold something else.
    /// </remarks>
    /// <param name="takenAt">The time now, which the copy is named after.</param>
    /// <returns>Whether a copy was made.</returns>
    /// <exception cref="BackupException">
    /// The folder does not exist or cannot be read, or no whole copy could be made. Then no older copy is removed either.
    /// </exception>
    public bool Add(BookkeepingFile file, DateTime takenAt)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (HasCopyOf(file))
        {
            return false;
        }

        var copyPath = System.IO.Path.Combine(Path, CopyName(file, takenAt) + Extension);
        try
        {
            file.BackupTo(copyPath);
        }
        catch (BookkeepingFileException e)
        {
            throw new BackupException(BackupErrorKind.NoAccess, $"{copyPath} could not be written.", e);
        }

        if (!IsWholeCopy(copyPath, file.Summary()))
        {
            Files.TryDelete(copyPath);
            throw new BackupException(BackupErrorKind.CopyNotWhole, $"{copyPath} was not whole when it was read back, so it was removed.");
        }

        foreach (var old in CopiesOf(file).Skip(CopiesKept))
        {
            // A copy that cannot be removed stays, and is tried again after the next backup.
            Files.TryDelete(old.Path);
        }

        return true;
    }

    /// <summary>
    /// The name of a copy of a file, without the extension: the file's name, the time the copy was made and the file's
    /// id, with a space between each.
    /// </summary>
    private static string CopyName(BookkeepingFile file, DateTime takenAt) =>
        $"{System.IO.Path.GetFileNameWithoutExtension(file.Path)} {takenAt.ToString(TimeFormat, CultureInfo.InvariantCulture)} {file.Id()}";

    /// <summary>
    /// When a copy was made and the id of the file that it is a copy of, as the last three words of its name say: the
    /// date, the time of day and the id. Null when the name is not that of a copy.
    /// </summary>
    private static (DateTime TakenAt, string FileId)? ReadName(string copyPath)
    {
        var words = System.IO.Path.GetFileNameWithoutExtension(copyPath).Split(' ');
        return words.Length >= 3 && TimeIn($"{words[^3]} {words[^2]}") is { } takenAt ? (takenAt, words[^1]) : null;
    }

    /// <summary>The time that a text gives in the form of a copy's name, or null when it is not such a time.</summary>
    private static DateTime? TimeIn(string text) =>
        DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    /// <summary>
    /// Whether a copy, read back as a restore would read it, holds the same books as the file: the same revision and
    /// as many vouchers and documents.
    /// </summary>
    private static bool IsWholeCopy(string copyPath, FileSummary original)
    {
        try
        {
            var copied = BookkeepingFile.ReadCopy(copyPath);
            return copied.Revision == original.Revision
                && copied.VoucherCount == original.VoucherCount
                && copied.DocumentCount == original.DocumentCount;
        }
        catch (BookkeepingFileException)
        {
            return false;
        }
    }

    private void RequireFolder()
    {
        if (!Directory.Exists(Path))
        {
            throw new BackupException(BackupErrorKind.FolderNotFound, $"There is no folder {Path}.");
        }
    }

    /// <summary>
    /// The files in the folder whose extension is a copy's. Only an extension of three characters also matches longer
    /// ones in a search pattern, so the pattern is enough.
    /// </summary>
    private string[] FilesWithTheExtension()
    {
        RequireFolder();
        try
        {
            return Directory.GetFiles(Path, "*" + Extension);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BackupException(BackupErrorKind.NoAccess, $"{Path} cannot be read.", e);
        }
    }
}
