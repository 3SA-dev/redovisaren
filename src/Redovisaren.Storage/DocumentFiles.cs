using System.Security.Cryptography;

namespace Redovisaren.Storage;

/// <summary>
/// Why a file cannot be attached as a document, or why a stored document cannot be shown. The user interface shows
/// Swedish text.
/// </summary>
public enum DocumentFileErrorKind
{
    /// <summary>The file is not a PDF file or a JPEG or PNG image.</summary>
    UnsupportedType,

    /// <summary>The file is larger than <see cref="DocumentFiles.MaxMegabytes"/>.</summary>
    TooLarge,

    /// <summary>The file has nothing in it.</summary>
    Empty,

    /// <summary>The file cannot be read: it has been moved, it is open in another program, or access to it is denied.</summary>
    CannotRead,

    /// <summary>A stored document cannot be written where another program can show it, for example because the disk is full.</summary>
    CannotWrite,
}

public sealed class DocumentFileException(DocumentFileErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public DocumentFileErrorKind Kind { get; } = kind;
}

/// <summary>
/// The files that can be attached as documents (underlag), such as receipts and invoices: PDF files, and JPEG and PNG
/// images of receipts on paper. A stored document is shown with the computer's own program for its type, so the
/// program neither takes nor shows other types, such as programs or documents that can run macros.
/// </summary>
public static class DocumentFiles
{
    /// <summary>
    /// The largest file that is attached. A receipt or an invoice is far smaller, so a larger file is most likely the
    /// wrong one, and every document makes the bookkeeping file and its backups larger.
    /// </summary>
    public const int MaxMegabytes = 20;

    private const long MaxBytes = MaxMegabytes * 1024L * 1024L;

    /// <summary>The content type of each file name extension that the program takes.</summary>
    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
    };

    /// <summary>The file name extensions that the program takes, such as ".pdf", for a file window's filter.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [.. ContentTypes.Keys];

    /// <summary>
    /// Writes a stored document to a file of its own in a folder, such as a folder for temporary files, so that
    /// another program can show it. A file that already holds exactly the document is not written again.
    /// </summary>
    /// <param name="fileName">The document's file name, whose extension decides which program shows it.</param>
    /// <param name="data">The document's content.</param>
    /// <param name="folder">The folder to write in.</param>
    /// <returns>The path of the written file.</returns>
    /// <exception cref="DocumentFileException">The document is not of a type the program takes, or it cannot be written.</exception>
    public static string WriteForViewing(string fileName, byte[] data, string folder)
    {
        ArgumentNullException.ThrowIfNull(data);
        var name = SafeFileName(fileName);

        // The computer opens the file with the program for its type, and the name may have been changed outside the
        // program, so only a type that the program takes is written.
        _ = ContentTypeOf(name);

        // A folder per content keeps documents with the same name apart. It is named by a fingerprint of the
        // content, worked out here rather than read from the bookkeeping file, so that it can be no other document's.
        var path = Path.Combine(folder, Fingerprint(data), name);
        try
        {
            // The file is compared with the document, because another program may have changed it, for example a
            // viewer that saves notes into it. The user must always see the document as it was attached.
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(data))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, data);
            }

            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentFileException(DocumentFileErrorKind.CannotWrite, $"{path} could not be written.", e);
        }
    }

    /// <summary>
    /// Checks that a document can be attached: that it is of a type that the program takes, not empty and not too large.
    /// </summary>
    /// <param name="fileName">The name of the file the document comes from, whose extension gives its type.</param>
    /// <param name="size">The document's size in bytes.</param>
    /// <returns>The document's content type, such as "application/pdf".</returns>
    /// <exception cref="DocumentFileException">The document cannot be attached.</exception>
    internal static string Check(string fileName, long size)
    {
        var contentType = ContentTypeOf(fileName);
        return size switch
        {
            0 => throw new DocumentFileException(DocumentFileErrorKind.Empty, $"{fileName} is empty."),
            > MaxBytes => throw new DocumentFileException(DocumentFileErrorKind.TooLarge, $"{fileName} is larger than {MaxMegabytes} MB."),
            _ => contentType,
        };
    }

    /// <summary>Reads a file to attach. Its type and size are checked first, so that a file that cannot be attached is never read.</summary>
    /// <exception cref="DocumentFileException">The file cannot be read or attached.</exception>
    internal static byte[] Read(string path)
    {
        try
        {
            Check(path, new FileInfo(path).Length);
            return File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentFileException(DocumentFileErrorKind.CannotRead, $"{path} could not be read.", e);
        }
    }

    /// <summary>A fingerprint of a document's content, which tells documents apart and finds the same document twice.</summary>
    internal static string Fingerprint(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    /// <exception cref="DocumentFileException">The program does not take files of the type.</exception>
    private static string ContentTypeOf(string fileName) =>
        ContentTypes.GetValueOrDefault(Path.GetExtension(fileName))
        ?? throw new DocumentFileException(DocumentFileErrorKind.UnsupportedType, $"{fileName} is not a PDF file or a JPEG or PNG image.");

    /// <summary>
    /// A file name without folders and without characters that a file name cannot have, so that a document is always
    /// written in its own folder, even if its name was changed outside the program.
    /// </summary>
    private static string SafeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(Path.GetFileName(fileName).Select(c => invalid.Contains(c) ? '_' : c));
    }
}
