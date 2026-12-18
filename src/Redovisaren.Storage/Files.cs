namespace Redovisaren.Storage;

/// <summary>Files that the program made itself and removes again.</summary>
internal static class Files
{
    /// <summary>
    /// Removes a file, if it can. A file that cannot be removed, for example on a drive that was taken out, stays.
    /// </summary>
    public static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not reported: the program only removes its own files to tidy up after something else, and that is what
            // the caller reports, such as a copy that could not be written.
        }
    }
}
