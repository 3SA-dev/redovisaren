using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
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
            var unbalanced = new VoucherDraft(new(2026, 3, 1), "Obalans", [Line(OfficeSupplies, 1.00m), Line(OwnerLoan, -0.99m)]);
            Assert.False(file.BookWithReceipt(unbalanced).Succeeded);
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
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
        }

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
    public void ACopyIsReadWithoutChangingIt()
    {
        using var file = CreateFile(_folder);
        file.BookWithReceipt(PurchaseWithVat());
        var copy = _folder.File("kopia.redovisaren-backup");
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
        var copy = _folder.File("kopia.redovisaren-backup");
        file.BackupTo(copy);
        var before = File.ReadAllBytes(copy);

        using var restored = BookkeepingFile.Restore(copy, _folder.File("återställd" + BookkeepingFile.Extension));

        Assert.Equivalent(file.Ledger(Year2026()).Vouchers, restored.Ledger(Year2026()).Vouchers, strict: true);
        Assert.Equal(file.ReadAttachment(file.AttachmentsOf(Year2026(), 1)[0].Id), restored.ReadAttachment(restored.AttachmentsOf(Year2026(), 1)[0].Id));
        Assert.Equal(file.Revision(), restored.Revision());
        Assert.Equal(before, File.ReadAllBytes(copy));
    }

    [Fact]
    public void RestoringNeverOverwritesAFile()
    {
        var existing = _folder.File("finns" + BookkeepingFile.Extension);
        File.WriteAllText(existing, "viktigt");
        using var file = CreateFile(_folder);
        var copy = _folder.File("kopia.redovisaren-backup");
        file.BackupTo(copy);

        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => BookkeepingFile.Restore(copy, existing)));

        Assert.Equal("viktigt", File.ReadAllText(existing));
    }

    [Fact]
    public void RefusesACopyThatIsNotAWholeBookkeepingFile()
    {
        var notBooks = _folder.File("anteckningar.redovisaren-backup");
        File.WriteAllText(notBooks, "Det här är ingen bokföring.");
        var damaged = _folder.File("skadad.redovisaren-backup");
        using (var file = CreateFile(_folder))
        {
            file.BackupTo(damaged);
        }

        // A page in the middle of the copy, where SQLite keeps one of the tables, is overwritten.
        Assert.True(new FileInfo(damaged).Length > 5 * 4096);
        using (var stream = File.OpenWrite(damaged))
        {
            stream.Position = 4 * 4096;
            stream.Write(Enumerable.Repeat((byte)0xFF, 4096).ToArray());
        }

        var destination = _folder.File("återställd" + BookkeepingFile.Extension);
        Assert.Equal(BookkeepingFileErrorKind.NotFound, ErrorKindOf(() => BookkeepingFile.ReadCopy(_folder.File("saknas.redovisaren-backup"))));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.ReadCopy(notBooks)));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.ReadCopy(damaged)));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Restore(damaged, destination)));
        Assert.Null(BookkeepingFile.RevisionOf(notBooks));
        Assert.False(File.Exists(destination));
    }
}
