using System.IO;

namespace Redovisaren.App;

/// <summary>
/// Remembers which bookkeeping file was open last, so that the program opens it again at the next
/// start. Only the path is kept, in a small text file of the program's own.
/// </summary>
/// <param name="storePath">The text file that holds the path.</param>
public sealed class RecentFile(string storePath)
{
    /// <summary>The store of the Windows user who runs the program.</summary>
    public static RecentFile ForCurrentUser() =>
        In(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Redovisaren"));

    /// <summary>The store in a folder of the program's own.</summary>
    public static RecentFile In(string folder) => new(Path.Combine(folder, "senaste-fil.txt"));

    /// <summary>The path of the file that was open last, or null if there is none.</summary>
    public string? Load()
    {
        try
        {
            var path = File.ReadAllText(storePath).Trim();
            return path.Length > 0 ? path : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing stored yet, or the store cannot be read: the program starts on the start page.
            return null;
        }
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(storePath)!);
            File.WriteAllText(storePath, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Only a convenience: if it cannot be stored, the next start shows the start page.
        }
    }
}
