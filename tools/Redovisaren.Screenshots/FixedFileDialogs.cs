using System.IO;
using Redovisaren.App;
using Redovisaren.Storage;

namespace Redovisaren.Screenshots;

/// <summary>
/// File windows that are never shown: they always choose the same files, in the folder of the bookkeeping file, except
/// that a copy of an invoice goes in the folder of the screenshots, so that it can be looked at with them.
/// </summary>
internal sealed class FixedFileDialogs(string filePath, string copyFolder) : IFileDialogs
{
    private string Folder => Path.GetDirectoryName(filePath)!;

    /// <summary>The bookkeeping file, or once it is made, a file next to it for a restored copy.</summary>
    public string? ChooseNewFile(string companyName) =>
        File.Exists(filePath) ? Path.Combine(Folder, companyName + " återställd" + BookkeepingFile.Extension) : filePath;

    public string? ChooseFileToOpen() => filePath;

    /// <summary>The name of the made-up document that <see cref="ChooseDocuments"/> chooses.</summary>
    public string DocumentName { get; set; } = "kvitto-kontorsmaterial.pdf";

    /// <summary>The made-up document named <see cref="DocumentName"/>, as the only file chosen.</summary>
    public IReadOnlyList<string> ChooseDocuments(string title) => [MadeUpDocument(DocumentName)];

    /// <summary>
    /// A made-up document next to the bookkeeping file. Only its type and size are checked, so a few bytes do. Its name
    /// is in it too, so that each document is a document of its own, and the same name gives the same document.
    /// </summary>
    public string MadeUpDocument(string name)
    {
        var path = Path.Combine(Folder, name);
        File.WriteAllText(path, $"%PDF-1.4\n% Ett påhittat underlag för skärmbilderna: {name}\n%%EOF\n");
        return path;
    }

    /// <summary>A folder next to the bookkeeping file, which stands for a USB stick.</summary>
    public string? ChooseBackupFolder(string? current) => Directory.CreateDirectory(Path.Combine(Folder, "kopior")).FullName;

    /// <summary>The newest copy in the backup folder.</summary>
    public string? ChooseBackupCopy(string? folder) =>
        Directory.GetFiles(folder ?? throw new InvalidOperationException("No backup folder is chosen."), "*" + BackupFolder.Extension)
            .MaxBy(BackupFolder.TakenAt);

    /// <summary>A file with the invoice's name in the folder of the screenshots.</summary>
    public string? ChooseInvoiceCopy(string fileName) => Path.Combine(copyFolder, fileName);
}
