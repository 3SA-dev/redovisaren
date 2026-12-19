using System.IO;

namespace Redovisaren.App;

/// <summary>The folders on the computer where the program keeps small files of its own, apart from the bookkeeping files.</summary>
internal static class ProgramFolders
{
    private const string Name = "Redovisaren";

    /// <summary>Where the program remembers things between starts for the Windows user who runs it.</summary>
    public static string Remembered => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);

    /// <summary>
    /// Where documents are written for another program to read. They stay there until Windows cleans up its temporary
    /// files, so a document that is opened again is not written again.
    /// </summary>
    public static string Temporary => Path.Combine(Path.GetTempPath(), Name);
}
