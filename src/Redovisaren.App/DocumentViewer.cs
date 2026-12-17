using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>Shows an attached document with the computer's own program for its type, such as a PDF reader.</summary>
internal static class DocumentViewer
{
    /// <summary>
    /// Where documents are written for the other program to read. They stay there until Windows cleans up its
    /// temporary files, so a document that is opened again is not written again.
    /// </summary>
    private static string Folder => Path.Combine(Path.GetTempPath(), "Redovisaren");

    /// <summary>Opens a document. Returns why it could not be opened, or null when it was.</summary>
    public static string? Open(BookkeepingFile file, AttachmentInfo document)
    {
        try
        {
            var path = DocumentFiles.WriteForViewing(document.FileName, file.ReadAttachment(document.Id), Folder);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            return null;
        }
        catch (DocumentFileException e)
        {
            return Texts.DocumentFileError(e.Kind);
        }
        catch (Win32Exception)
        {
            return Strings.DocumentNoViewer;
        }
    }
}
