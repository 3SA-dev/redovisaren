using System.ComponentModel;
using System.Diagnostics;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>Shows an attached document with the computer's own program for its type, such as a PDF reader.</summary>
internal static class DocumentViewer
{
    /// <summary>Opens a document. Returns why it could not be opened, or null when it was.</summary>
    public static string? Open(BookkeepingFile file, DocumentInfo document) => Open(document.FileName, file.ReadDocument(document.Id));

    /// <summary>Opens the content of a document under a file name. Returns why it could not be opened, or null when it was.</summary>
    /// <param name="fileName">The document's file name, whose extension decides which program shows it.</param>
    /// <param name="data">The document's content.</param>
    public static string? Open(string fileName, byte[] data)
    {
        try
        {
            var path = DocumentFiles.WriteForViewing(fileName, data, ProgramFolders.Temporary);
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
