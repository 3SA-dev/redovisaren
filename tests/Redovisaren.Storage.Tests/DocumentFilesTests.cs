using static Redovisaren.Storage.Tests.TestFiles;

namespace Redovisaren.Storage.Tests;

public sealed class DocumentFilesTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void StoresAPdfFromTheComputerWithItsNameAndType()
    {
        using var file = CreateFile(_folder);
        var path = WriteFile("Kvitto.PDF", [1, 2, 3]);

        var added = file.AddAttachmentFrom(path).Attachment;

        Assert.Equal(("Kvitto.PDF", "application/pdf"), (added.FileName, added.ContentType));
        Assert.Equal(added.Id, Assert.Single(file.Inbox()).Id);
        Assert.Equal([1, 2, 3], file.ReadAttachment(added.Id));
    }

    [Theory]
    [InlineData("program.exe", 3, DocumentFileErrorKind.UnsupportedType)]
    [InlineData("kalkyl.xlsm", 3, DocumentFileErrorKind.UnsupportedType)]
    [InlineData("kvitto", 3, DocumentFileErrorKind.UnsupportedType)]
    [InlineData("tom.pdf", 0, DocumentFileErrorKind.Empty)]
    [InlineData("stor.pdf", (DocumentFiles.MaxMegabytes * 1024L * 1024L) + 1, DocumentFileErrorKind.TooLarge)]
    public void RefusesADocumentThatCannotBeAReceipt(string name, long size, DocumentFileErrorKind expected)
    {
        using var file = CreateFile(_folder);
        var path = _folder.File(name);
        using (var stream = File.Create(path))
        {
            stream.SetLength(size);
        }

        // A document that comes without a file on the computer, such as a photo from the phone, is checked the same way.
        var fromFile = Assert.Throws<DocumentFileException>(() => file.AddAttachmentFrom(path));
        var fromContent = Assert.Throws<DocumentFileException>(() => file.AddAttachment(name, new byte[size]));

        Assert.Equal((expected, expected), (fromFile.Kind, fromContent.Kind));
        Assert.Empty(file.Inbox());
    }

    [Fact]
    public void SaysWhenAFileCannotBeRead()
    {
        using var file = CreateFile(_folder);

        var error = Assert.Throws<DocumentFileException>(() => file.AddAttachmentFrom(_folder.File("flyttad.pdf")));

        Assert.Equal(DocumentFileErrorKind.CannotRead, error.Kind);
    }

    [Fact]
    public void WritesADocumentForViewingOncePerContent()
    {
        var viewing = _folder.File("visas");

        var first = DocumentFiles.WriteForViewing("kvitto.pdf", [1, 2, 3], viewing);
        var again = DocumentFiles.WriteForViewing("kvitto.pdf", [1, 2, 3], viewing);
        var other = DocumentFiles.WriteForViewing("kvitto.pdf", [4, 5, 6], viewing);

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(first));
        Assert.Equal([4, 5, 6], File.ReadAllBytes(other));
        Assert.All([first, other], path => Assert.Equal("kvitto.pdf", Path.GetFileName(path)));
    }

    [Fact]
    public void WritesADocumentAgainIfAnotherProgramChangedTheFile()
    {
        var viewing = _folder.File("visas");
        var path = DocumentFiles.WriteForViewing("kvitto.pdf", [1, 2, 3], viewing);
        File.WriteAllBytes(path, [1, 2, 9]);

        Assert.Equal(path, DocumentFiles.WriteForViewing("kvitto.pdf", [1, 2, 3], viewing));

        Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
    }

    [Fact]
    public void WritesNothingForATypeItCannotShow()
    {
        var viewing = _folder.File("visas");

        var error = Assert.Throws<DocumentFileException>(() => DocumentFiles.WriteForViewing("program.exe", [1, 2, 3], viewing));

        Assert.Equal(DocumentFileErrorKind.UnsupportedType, error.Kind);
        Assert.False(Directory.Exists(viewing));
    }

    [Fact]
    public void KeepsADocumentWhoseNameHasFoldersInsideTheFolder()
    {
        var viewing = _folder.File("visas");

        var path = DocumentFiles.WriteForViewing("../../utanför.pdf", [1, 2, 3], viewing);

        Assert.StartsWith(Path.GetFullPath(viewing) + Path.DirectorySeparatorChar, Path.GetFullPath(path), StringComparison.Ordinal);
        Assert.Equal("utanför.pdf", Path.GetFileName(path));
    }

    private string WriteFile(string name, byte[] data)
    {
        var path = _folder.File(name);
        File.WriteAllBytes(path, data);
        return path;
    }
}
