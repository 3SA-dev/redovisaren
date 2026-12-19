using System.ComponentModel;
using System.Diagnostics;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>Shows an attached document with the computer's own program for its type, such as a PDF reader.</summary>
internal static class DocumentViewer
{
    /// <summary>Opens a document. Returns why it could not be opened, or null when it was.</summary>
    public static string? Open(BookkeepingFile file, DocumentInfo document)
    {
        try
        {
            var path = DocumentFiles.WriteForViewing(document.FileName, file.ReadDocument(document.Id), ProgramFolders.Temporary);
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
