using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App;

/// <summary>What became of files added to the inbox, as sentences for the owner.</summary>
/// <param name="Added">How many files were added, or null when none was.</param>
/// <param name="Refusals">Why the others were not, a line for each, or null.</param>
public sealed record InboxIntake(string? Added, string? Refusals);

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
    public static string? Store(BookkeepingFile file, string path, Func<AddDocumentResult, string?> accept)
    {
        try
        {
            return accept(file.AddDocumentFrom(path));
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
    public static List<string> StoreEach(BookkeepingFile file, IReadOnlyList<string> paths, Func<AddDocumentResult, string?> accept)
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

    /// <summary>Adds files to the inbox, such as receipts that the owner drops on the window, and says what became of them.</summary>
    /// <param name="file">The bookkeeping file.</param>
    /// <param name="paths">The files to add.</param>
    public static InboxIntake AddToInbox(BookkeepingFile file, IReadOnlyList<string> paths)
    {
        // A file whose exact content the bookkeeping file has already is not added again, and the sentence says where it is.
        var year = file.CurrentFiscalYear();
        var refusals = StoreEach(file, paths, stored => stored.AlreadyExisted ? Texts.AlreadyStored(stored.Document, year) : null);
        var added = paths.Count - refusals.Count;
        return new InboxIntake(added > 0 ? Texts.SavedNow(Strings.InboxFilesAdded, added) : null, Texts.OnePerLine(refusals));
    }
}
