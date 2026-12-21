using System.IO;
using Microsoft.Win32;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>
/// The windows where the user chooses a file. An interface, so that the program's pages can be
/// drawn for screenshots without them.
/// </summary>
public interface IFileDialogs
{
    /// <summary>Asks where a new bookkeeping file should be saved. Null when the user cancels.</summary>
    /// <param name="companyName">The company's name, which the file is named after at first.</param>
    string? ChooseNewFile(string companyName);

    /// <summary>Asks which bookkeeping file to open. Null when the user cancels.</summary>
    string? ChooseFileToOpen();

    /// <summary>Asks which files to take as documents (underlag), such as receipts, one or more. None when the user cancels.</summary>
    /// <param name="title">The window's title, which says where the files go, such as to a voucher or to the inbox.</param>
    IReadOnlyList<string> ChooseDocuments(string title);

    /// <summary>Asks which folder the backups go in. Null when the user cancels.</summary>
    /// <param name="current">The folder that was chosen before, or null.</param>
    string? ChooseBackupFolder(string? current);

    /// <summary>Asks which backup copy to restore. Null when the user cancels.</summary>
    /// <param name="folder">The backup folder, where the window starts, or null.</param>
    string? ChooseBackupCopy(string? folder);

    /// <summary>Asks where a copy of an invoice is saved. Null when the user cancels.</summary>
    /// <param name="fileName">The invoice's file name, such as "Faktura 1.pdf", which the copy is named after at first.</param>
    string? ChooseInvoiceCopy(string fileName);
}

/// <summary>The file windows of Windows itself.</summary>
public sealed class FileDialogs : IFileDialogs
{
    private static string Filter => FilterFor(Strings.BookkeepingFiles, "*" + BookkeepingFile.Extension);

    public string? ChooseNewFile(string companyName)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.NewFileDialogTitle,
            Filter = Filter,
            DefaultExt = BookkeepingFile.Extension,
            AddExtension = true,
            FileName = FileNameFor(companyName),

            // The program never writes over a file, and says so itself if one is in the way.
            OverwritePrompt = false,
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? ChooseFileToOpen()
    {
        var dialog = new OpenFileDialog { Title = Strings.OpenFileDialogTitle, Filter = Filter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <summary>A window that shows the files that can be documents: PDF files and images.</summary>
    public IReadOnlyList<string> ChooseDocuments(string title)
    {
        var patterns = string.Join(";", DocumentFiles.Extensions.Select(extension => "*" + extension));
        var dialog = new OpenFileDialog { Title = title, Filter = FilterFor(Strings.DocumentFiles, patterns), Multiselect = true };
        return dialog.ShowDialog() == true ? dialog.FileNames : [];
    }

    public string? ChooseBackupFolder(string? current)
    {
        var dialog = new OpenFolderDialog { Title = Strings.ChooseBackupFolderDialogTitle, InitialDirectory = ExistingFolder(current) };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public string? ChooseBackupCopy(string? folder)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ChooseBackupCopyDialogTitle,
            Filter = FilterFor(Strings.BackupCopies, "*" + BackupFolder.Extension),
            InitialDirectory = ExistingFolder(folder),
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <summary>A window that saves a PDF file, which asks before it replaces a file with the same name.</summary>
    public string? ChooseInvoiceCopy(string fileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.InvoiceCopyDialogTitle,
            Filter = FilterFor(Strings.PdfFiles, "*.pdf"),
            DefaultExt = ".pdf",
            AddExtension = true,
            FileName = fileName,
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <summary>A file window's filter: the name of a kind of file, and the patterns of the files that it shows.</summary>
    /// <param name="patterns">One pattern, such as "*.pdf", or several with semicolons between them.</param>
    private static string FilterFor(string name, string patterns) => $"{name} ({patterns})|{patterns}";

    /// <summary>
    /// A folder for a window to start in, or "" for the window's own choice when the folder is not there, such as on a
    /// USB stick that is not plugged in.
    /// </summary>
    private static string ExistingFolder(string? folder) => Directory.Exists(folder) ? folder : "";

    /// <summary>The company's name without the characters that a file name cannot have.</summary>
    private static string FileNameFor(string companyName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var name = string.Concat(companyName.Where(c => !invalid.Contains(c))).Trim();
        return name.Length > 0 ? name : Strings.DefaultFileName;
    }
}
