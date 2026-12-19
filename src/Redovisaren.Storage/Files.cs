namespace Redovisaren.Storage;

/// <summary>Help with files and folders on the computer.</summary>
public static class Files
{
    /// <summary>
    /// Whether an exception says that a file or folder could not be used, for example because it is missing, in use,
    /// write-protected or on a drive that was taken out, or because the user may not use it.
    /// </summary>
    public static bool IsAccessError(Exception e) => e is IOException or UnauthorizedAccessException;

    /// <summary>
    /// Removes a file that the program made itself, if it can. A file that cannot be removed, for example on a drive
    /// that was taken out, stays.
    /// </summary>
    internal static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (IsAccessError(e))
        {
            // Not reported: the program only removes its own files to tidy up after something else, and that is what
            // the caller reports, such as a copy that could not be written.
        }
    }
}
