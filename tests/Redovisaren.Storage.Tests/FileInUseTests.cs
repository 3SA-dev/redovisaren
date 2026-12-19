using static Redovisaren.Storage.Tests.TestFiles;

namespace Redovisaren.Storage.Tests;

/// <summary>
/// Opening a file that is in use. Each refusal waits out the file's busy timeout of two seconds, so these tests are a
/// class of their own, which runs beside the other classes.
/// </summary>
public sealed class FileInUseTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AFileCanOnlyBeOpenInOnePlaceAtATime()
    {
        var path = CreateAndClose(_folder, created => Assert.Equal(BookkeepingFileErrorKind.InUse, ErrorKindOf(() => BookkeepingFile.Open(created.Path))));

        using var opened = BookkeepingFile.Open(path);

        Assert.Equal(BookkeepingFileErrorKind.InUse, ErrorKindOf(() => BookkeepingFile.Open(path)));
    }

    [Fact]
    public void AFileThatAnotherProgramIsReadingCannotBeOpened()
    {
        var path = CreateAndClose(_folder, _ => { });
        using var otherProgram = RawConnection(path);
        RawExecute(otherProgram, "BEGIN; SELECT count(*) FROM account;");

        Assert.Equal(BookkeepingFileErrorKind.InUse, ErrorKindOf(() => BookkeepingFile.Open(path)));
    }
}
