namespace Redovisaren.Storage;

/// <summary>Files that the program made itself and removes again.</summary>
internal static class Files
{
    /// <summary>
    /// Removes a file, if it can. A file that cannot be removed, for example on a drive that was taken out, stays,
    /// and the caller says whether that matters.
    /// </summary>
    /// <returns>Whether the file is gone.</returns>
    public static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
