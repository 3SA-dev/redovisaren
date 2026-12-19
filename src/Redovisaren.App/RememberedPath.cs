using System.IO;

namespace Redovisaren.App;

/// <summary>
/// A path that the program remembers between starts, such as the bookkeeping file that was open last.
/// Only the path is kept, in a small text file of the program's own.
/// </summary>
/// <param name="storePath">The text file that holds the path.</param>
public sealed class RememberedPath(string storePath)
{
    /// <summary>The remembered path, or null if there is none.</summary>
    public string? Load()
    {
        try
        {
            var path = File.ReadAllText(storePath).Trim();
            return path.Length > 0 ? path : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing stored yet, or the store cannot be read: the program goes on as if nothing were remembered.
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
            // If it cannot be stored, the program has to be told again after the next start.
        }
    }
}

/// <summary>What the program remembers between starts.</summary>
/// <param name="RecentFile">The bookkeeping file that was open last, which the program opens again at the next start.</param>
/// <param name="BackupFolder">
/// The folder for the copies of the bookkeeping files. It belongs to the computer rather than to a file, since a USB
/// stick can get another drive letter on another computer.
/// </param>
public sealed record RememberedPaths(RememberedPath RecentFile, RememberedPath BackupFolder)
{
    /// <summary>What the program remembers for the Windows user who runs it.</summary>
    public static RememberedPaths ForCurrentUser() =>
        In(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Redovisaren"));

    /// <summary>What the program remembers in a folder of its own.</summary>
    public static RememberedPaths In(string folder) => new(
        new RememberedPath(Path.Combine(folder, "senaste-fil.txt")),
        new RememberedPath(Path.Combine(folder, "backupmapp.txt")));
}
