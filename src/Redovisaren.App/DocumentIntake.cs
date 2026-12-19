using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>
/// Stores files that the owner chooses or drops, such as receipts, in the bookkeeping file as documents (underlag), and
/// says why a file was not taken.
/// </summary>
internal static class DocumentIntake
{
    /// <summary>Stores a file and hands the stored document on. Returns why the file was not taken, or null.</summary>
    /// <param name="file">The bookkeeping file.</param>
    /// <param name="path">The file to store.</param>
    /// <param name="accept">Takes the stored document, and returns why it did not, or null.</param>
    public static string? Store(BookkeepingFile file, string path, Func<AddAttachmentResult, string?> accept)
    {
        try
        {
            return accept(file.AddAttachmentFrom(path));
        }
        catch (DocumentFileException e)
        {
            return Texts.DocumentFileError(e.Kind);
        }
    }
}
