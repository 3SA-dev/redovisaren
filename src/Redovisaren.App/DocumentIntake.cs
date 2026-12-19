using Redovisaren.App.Resources;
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

    /// <summary>
    /// Stores several files, such as files that the owner drops on the window. Returns a sentence for each file that was
    /// not taken, with the file's name in front, so that each sentence says which file it is about.
    /// </summary>
    /// <param name="file">The bookkeeping file.</param>
    /// <param name="paths">The files to store.</param>
    /// <param name="accept">Takes each stored document, and returns why it did not, or null.</param>
    public static List<string> StoreEach(BookkeepingFile file, IReadOnlyList<string> paths, Func<AddAttachmentResult, string?> accept)
    {
        var refusals = new List<string>();
        foreach (var path in paths)
        {
            if (Store(file, path, accept) is { } refusal)
            {
                refusals.Add(Texts.WithFileName(path, refusal));
            }
        }

        return refusals;
    }

    /// <summary>
    /// Adds files to the inbox, such as receipts that the owner drops on the window. Returns sentences for the owner: how
    /// many files were added, or null when none was, and why the others were not, a line for each, or null.
    /// </summary>
    /// <param name="file">The bookkeeping file.</param>
    /// <param name="paths">The files to add.</param>
    public static (string? Added, string? Refusals) AddToInbox(BookkeepingFile file, IReadOnlyList<string> paths)
    {
        // A file whose exact content the bookkeeping file has already is not added again, and the sentence says where it is.
        var year = file.CurrentFiscalYear();
        var refusals = StoreEach(file, paths, stored => stored.AlreadyExisted ? Texts.AlreadyStored(stored.Attachment, year) : null);
        var added = paths.Count - refusals.Count;
        return (added > 0 ? Texts.SavedNow(Strings.InboxFilesAdded, added) : null, Texts.Lines(refusals));
    }
}
