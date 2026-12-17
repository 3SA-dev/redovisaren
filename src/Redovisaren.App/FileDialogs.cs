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

    /// <summary>Asks which file to attach to a voucher, such as a receipt. Null when the user cancels.</summary>
    string? ChooseDocument();
}

/// <summary>The file windows of Windows itself.</summary>
public sealed class FileDialogs : IFileDialogs
{
    private static string Filter => $"{Strings.BookkeepingFiles} (*{BookkeepingFile.Extension})|*{BookkeepingFile.Extension}";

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

    public string? ChooseDocument()
    {
        var patterns = string.Join(";", DocumentFiles.Extensions.Select(extension => "*" + extension));
        var dialog = new OpenFileDialog { Title = Strings.AttachDocumentDialogTitle, Filter = $"{Strings.DocumentFiles} ({patterns})|{patterns}" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <summary>The company's name without the characters that a file name cannot have.</summary>
    private static string FileNameFor(string companyName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var name = string.Concat(companyName.Where(c => !invalid.Contains(c))).Trim();
        return name.Length > 0 ? name : Strings.DefaultFileName;
    }
}
