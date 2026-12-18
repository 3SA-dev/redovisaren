using Redovisaren.Core.Accounting;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void EveryChangeGivesTheFileANewRevisionAndNothingElseDoes()
    {
        string path;
        string afterChanges;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            var created = file.Revision();

            file.BookWithReceipt(PurchaseWithVat());
            var afterBooking = file.Revision();
            file.AddAccount(new Account("7700", "Programvara", AccountType.Expense));
            afterChanges = file.Revision();

            // A refused voucher, with the receipt that is already stored, and reading change nothing.
            Assert.False(file.BookWithReceipt(Unbalanced()).Succeeded);
            _ = file.Ledger(Year2026());

            Assert.NotEqual(created, afterBooking);
            Assert.NotEqual(afterBooking, afterChanges);
            Assert.Equal(afterChanges, file.Revision());
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(afterChanges, reopened.Revision());
    }

    [Fact]
    public void AFileFromBeforeRevisionsGetsOneWhenItIsOpened()
    {
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, "DELETE FROM file_info WHERE key = 'revision'");
        }

        string first;
        using (var opened = BookkeepingFile.Open(path))
        {
            first = opened.Revision();
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(first, reopened.Revision());
    }

    [Fact]
    public void AFileFromBeforeIdsAndRevisionsGetsThemWhenItIsOpened()
    {
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, "DELETE FROM file_info WHERE key IN ('id', 'revision')");
        }

        string id;
        string revision;
        using (var opened = BookkeepingFile.Open(path))
        {
            id = opened.Id();
            revision = opened.Revision();
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(id, reopened.Id());
        Assert.Equal(revision, reopened.Revision());
    }

    [Fact]
    public void ACopyIsReadWithoutChangingIt()
    {
        using var file = CreateFile(_folder);
        file.BookWithReceipt(PurchaseWithVat());
        var copy = _folder.File("kopia" + BackupFolder.Extension);
        file.BackupTo(copy);
        var before = File.ReadAllBytes(copy);

        var summary = BookkeepingFile.ReadCopy(copy);

        Assert.Equal(Settings().CompanyName, summary.CompanyName);
        Assert.Equal([Year2026()], summary.FiscalYears);
        Assert.Equal(1, summary.VoucherCount);
        Assert.Equal(new DateOnly(2026, 3, 15), summary.LatestVoucherDate);
        Assert.Equal(1, summary.DocumentCount);
        Assert.Equal(file.Revision(), summary.Revision);
        Assert.Equal(file.Revision(), BookkeepingFile.RevisionOf(copy));
        Assert.Equal(before, File.ReadAllBytes(copy));
    }

    [Fact]
    public void RestoringACopyMakesANewFileWithTheSameBooks()
    {
        using var file = CreateFile(_folder);
        file.BookWithReceipt(PurchaseWithVat());
        var copy = _folder.File("kopia" + BackupFolder.Extension);
        file.BackupTo(copy);
        var before = File.ReadAllBytes(copy);

        using var restored = BookkeepingFile.Restore(copy, _folder.File("återställd" + BookkeepingFile.Extension));

        Assert.Equivalent(file.Ledger(Year2026()).Vouchers, restored.Ledger(Year2026()).Vouchers, strict: true);
        Assert.Equal(file.ReadAttachment(file.AttachmentsOf(Year2026(), 1)[0].Id), restored.ReadAttachment(restored.AttachmentsOf(Year2026(), 1)[0].Id));
        Assert.NotEqual(file.Id(), restored.Id());
        Assert.Equal(before, File.ReadAllBytes(copy));
    }

    [Fact]
    public void RefusesToOpenACopyAsTheBooks()
    {
        using var file = CreateFile(_folder);
        var copy = _folder.File("bolaget 2026-12-18 16.45.00" + BackupFolder.Extension);
        var renamed = _folder.File("bolaget" + BackupFolder.Extension.ToUpperInvariant());
        file.BackupTo(copy);
        file.BackupTo(renamed);
        var before = File.ReadAllBytes(copy);

        Assert.Equal(BookkeepingFileErrorKind.BackupCopy, ErrorKindOf(() => BookkeepingFile.Open(copy)));
        Assert.Equal(BookkeepingFileErrorKind.BackupCopy, ErrorKindOf(() => BookkeepingFile.Open(renamed)));

        Assert.Equal(before, File.ReadAllBytes(copy));
    }

    [Fact]
    public void RefusesACopyThatIsNotAWholeBookkeepingFile()
    {
        var notBooks = _folder.File("anteckningar" + BackupFolder.Extension);
        File.WriteAllText(notBooks, "Det här är ingen bokföring.");
        var damaged = _folder.File("skadad" + BackupFolder.Extension);
        CreateAndClose(_folder, file => file.BackupTo(damaged));

        // A page in the middle of the copy, where SQLite keeps one of the tables, is overwritten.
        Assert.True(new FileInfo(damaged).Length > 5 * 4096);
        using (var stream = File.OpenWrite(damaged))
        {
            stream.Position = 4 * 4096;
            stream.Write(Enumerable.Repeat((byte)0xFF, 4096).ToArray());
        }

        var destination = _folder.File("återställd" + BookkeepingFile.Extension);
        Assert.Equal(BookkeepingFileErrorKind.NotFound, ErrorKindOf(() => BookkeepingFile.ReadCopy(_folder.File("saknas" + BackupFolder.Extension))));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.ReadCopy(notBooks)));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.ReadCopy(damaged)));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Restore(damaged, destination)));
        Assert.Null(BookkeepingFile.RevisionOf(notBooks));
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public void ABackupIsACheckedCopyNamedAfterTheFileTheTimeAndTheFileId()
    {
        var backups = new BackupFolder(Directory.CreateDirectory(_folder.File("backup")).FullName);
        using var file = CreateFile(_folder);
        file.BookWithReceipt(PurchaseWithVat());

        Assert.True(backups.Add(file, new DateTime(2026, 12, 18, 16, 45, 12)));

        var copy = Assert.Single(backups.CopiesOf(file));
        Assert.Equal($"bolaget 2026-12-18 16.45.12 {file.Id()}{BackupFolder.Extension}", Path.GetFileName(copy.Path));
        Assert.Equal(new DateTime(2026, 12, 18, 16, 45, 12), copy.TakenAt);
        Assert.Equal(copy.TakenAt, BackupFolder.TakenAt(copy.Path));
        Assert.Equal(1, BookkeepingFile.ReadCopy(copy.Path).VoucherCount);

        // A copy whose name has lost the time was made when it was last written, at the latest.
        var renamed = _folder.File("omdöpt" + BackupFolder.Extension);
        File.Copy(copy.Path, renamed);
        File.SetLastWriteTime(renamed, new DateTime(2026, 12, 19, 8, 0, 0));
        Assert.Equal(new DateTime(2026, 12, 19, 8, 0, 0), BackupFolder.TakenAt(renamed));
    }

    [Fact]
    public void MakesACopyOnlyWhenTheBooksChangedSinceTheNewestCopy()
    {
        var backups = new BackupFolder(Directory.CreateDirectory(_folder.File("backup")).FullName);
        using var file = CreateFile(_folder);
        Assert.False(backups.HasCopyOf(file));

        Assert.True(backups.Add(file, new DateTime(2026, 12, 18, 16, 0, 0)));
        Assert.True(backups.HasCopyOf(file));
        Assert.False(backups.Add(file, new DateTime(2026, 12, 18, 16, 30, 0)));
        Assert.Single(backups.CopiesOf(file));

        file.BookWithReceipt(PurchaseWithVat());
        Assert.False(backups.HasCopyOf(file));

        Assert.True(backups.Add(file, new DateTime(2026, 12, 18, 17, 0, 0)));
        Assert.True(backups.HasCopyOf(file));
        Assert.Equal(2, backups.CopiesOf(file).Count);
    }

    [Fact]
    public void KeepsTheCopiesOfARestoredFileApartFromThoseOfTheFileItWasCopiedFrom()
    {
        var backups = new BackupFolder(Directory.CreateDirectory(_folder.File("backup")).FullName);
        using var file = CreateFile(_folder);
        Assert.True(backups.Add(file, new DateTime(2026, 12, 18, 16, 0, 0)));
        var copy = Assert.Single(backups.CopiesOf(file));

        // The copy is restored in another folder under the same name as the file, and changed and backed up there.
        using var otherFolder = new TempFolder();
        using var restored = BookkeepingFile.Restore(copy.Path, otherFolder.File(Path.GetFileName(file.Path)));
        restored.BookWithReceipt(PurchaseWithVat());
        Assert.True(backups.Add(restored, new DateTime(2026, 12, 18, 17, 0, 0)));

        Assert.Equal(copy, Assert.Single(backups.CopiesOf(file)));
        Assert.True(backups.HasCopyOf(file));
        Assert.Equal(new DateTime(2026, 12, 18, 17, 0, 0), Assert.Single(backups.CopiesOf(restored)).TakenAt);
    }

    [Fact]
    public void KeepsTheNewestCopiesOfTheFileAndRemovesNothingElse()
    {
        var folder = Directory.CreateDirectory(_folder.File("backup")).FullName;
        var backups = new BackupFolder(folder);
        using var file = CreateFile(_folder);
        using var otherFolder = new TempFolder();
        using var otherFileWithTheSameName = CreateFile(otherFolder);
        var oldCopies = MakeOldCopies(file, folder, BackupFolder.CopiesKept);
        string[] others =
        [
            Path.Combine(folder, "anteckningar.txt"),
            Path.Combine(folder, "annat 2026-01-01 00.00.00" + BackupFolder.Extension),
            Path.Combine(folder, "bolaget kopia" + BackupFolder.Extension),
            Path.Combine(folder, $"bolaget 2025-12-31 00.00.00 {otherFileWithTheSameName.Id()}{BackupFolder.Extension}"),
        ];
        foreach (var other in others)
        {
            File.WriteAllText(other, "rörs inte");
        }

        // The old copies hold the books as they are, so a backup now makes no copy and removes none.
        Assert.False(backups.Add(file, new DateTime(2026, 12, 18, 16, 0, 0)));
        Assert.All(oldCopies, copy => Assert.True(File.Exists(copy)));

        file.BookWithReceipt(PurchaseWithVat());
        Assert.True(backups.Add(file, new DateTime(2026, 12, 18, 16, 45, 0)));

        var kept = backups.CopiesOf(file);
        Assert.Equal(BackupFolder.CopiesKept, kept.Count);
        Assert.Equal(new DateTime(2026, 12, 18, 16, 45, 0), kept[0].TakenAt);
        Assert.False(File.Exists(oldCopies[0]));
        Assert.All(oldCopies.Skip(1), copy => Assert.True(File.Exists(copy)));
        Assert.All(others, other => Assert.Equal("rörs inte", File.ReadAllText(other)));
    }

    [Fact]
    public void ACopyThatCannotBeMadeLeavesTheOldCopies()
    {
        var folder = Directory.CreateDirectory(_folder.File("backup")).FullName;
        var backups = new BackupFolder(folder);
        using var file = CreateFile(_folder);
        var oldCopies = MakeOldCopies(file, folder, BackupFolder.CopiesKept);
        file.BookWithReceipt(PurchaseWithVat());

        // A folder with the new copy's name stands where the copy would be written.
        Directory.CreateDirectory(Path.Combine(folder, $"bolaget 2026-12-18 16.45.00 {file.Id()}{BackupFolder.Extension}"));

        var error = Assert.Throws<BackupException>(() => backups.Add(file, new DateTime(2026, 12, 18, 16, 45, 0)));

        Assert.Equal(BackupErrorKind.NoAccess, error.Kind);
        Assert.All(oldCopies, copy => Assert.True(File.Exists(copy)));
    }

    [Fact]
    public void AFolderThatIsNotThereIsReportedAsSuch()
    {
        var backups = new BackupFolder(_folder.File("usb-minnet"));
        using var file = CreateFile(_folder);

        Assert.Equal(BackupErrorKind.FolderNotFound, Assert.Throws<BackupException>(() => backups.Add(file, new DateTime(2026, 12, 18, 16, 45, 0))).Kind);
        Assert.Equal(BackupErrorKind.FolderNotFound, Assert.Throws<BackupException>(() => backups.HasCopyOf(file)).Kind);
        Assert.False(Directory.Exists(backups.Path));
    }

    /// <summary>
    /// Copies of the file as they were made on earlier days, one minute apart from 1.1.2026, oldest first. All are copies of
    /// the file as it is now, so a test changes the file before it backs the file up again.
    /// </summary>
    private static List<string> MakeOldCopies(BookkeepingFile file, string folder, int count)
    {
        var first = Path.Combine(folder, $"bolaget 2026-01-01 00.00.00 {file.Id()}{BackupFolder.Extension}");
        file.BackupTo(first);
        List<string> copies = [first];
        for (var minute = 1; minute < count; minute++)
        {
            var copy = Path.Combine(folder, $"bolaget 2026-01-01 00.{minute:00}.00 {file.Id()}{BackupFolder.Extension}");
            File.Copy(first, copy);
            copies.Add(copy);
        }

        return copies;
    }
}
