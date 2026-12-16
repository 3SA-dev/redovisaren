using System.IO;

namespace Redovisaren.App;

/// <summary>
/// The folders that OneDrive keeps in sync. A bookkeeping file does not belong there: OneDrive can
/// copy the file while the program is writing in it, and then the copy can be broken. The owner
/// keeps the books outside cloud services anyway (docs/plan.md).
/// </summary>
public static class CloudFolders
{
    /// <summary>The environment variables in which OneDrive gives the folders it syncs.</summary>
    private static readonly string[] OneDriveVariables = ["OneDrive", "OneDriveConsumer", "OneDriveCommercial"];

    /// <summary>Whether a path is inside a folder that OneDrive syncs.</summary>
    public static bool Contain(string path)
    {
        var fullPath = Path.GetFullPath(path);
        foreach (var variable in OneDriveVariables)
        {
            var folder = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrEmpty(folder))
            {
                continue;
            }

            // The separator at the end keeps C:\OneDrive2 from counting as inside C:\OneDrive.
            var inside = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(inside, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
