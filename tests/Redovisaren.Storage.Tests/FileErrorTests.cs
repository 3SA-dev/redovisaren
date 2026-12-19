using Redovisaren.Core;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class FileErrorTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void RefusesAFileThatIsNotABookkeepingFileAndLeavesItAsItWas()
    {
        var text = _folder.File("anteckningar" + BookkeepingFile.Extension);
        File.WriteAllText(text, "Det här är ingen bokföring.");
        var otherDatabase = _folder.File("annan.db");
        using (var raw = RawConnection(otherDatabase))
        {
            RawExecute(raw, "PRAGMA journal_mode = WAL; CREATE TABLE t (x INTEGER);");
        }

        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Open(text)));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Open(otherDatabase)));

        Assert.Equal("Det här är ingen bokföring.", File.ReadAllText(text));
        using var check = RawConnection(otherDatabase);
        using var journalMode = check.CreateCommand();
        journalMode.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", journalMode.ExecuteScalar());
    }

    [Theory]
    [InlineData("DROP TABLE payment_method")]
    [InlineData("UPDATE fiscal_year SET start_date = '2026-02-30'")]
    [InlineData("UPDATE account SET name = char(9) WHERE number = '7600'")]
    [InlineData("PRAGMA user_version = 0")]
    [InlineData("INSERT INTO opening_balance VALUES (1, '1910', 9223372036854775807), (1, '2330', 1)")]
    public void RefusesADamagedFile(string damage)
    {
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, damage);
        }

        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Open(path)));
    }

    [Fact]
    public void RefusesAFileFromANewerVersionOfTheProgramAndLeavesItAsItWas()
    {
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, $"PRAGMA user_version = {Schema.Version + 1}");
        }

        Assert.Equal(BookkeepingFileErrorKind.NewerVersion, ErrorKindOf(() => BookkeepingFile.Open(path)));
        Assert.Equal(BookkeepingFileErrorKind.NewerVersion, ErrorKindOf(() => BookkeepingFile.ReadCopy(path)));
        Assert.Equal(Schema.Version + 1, VersionOf(path));
    }

    [Fact]
    public void RefusesAWriteProtectedFileBeforeAnythingIsBooked()
    {
        var path = CreateAndClose(_folder, _ => { });
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.SkipWhen(CanWrite(path), "This user can write to write-protected files, as root can on Linux, so the case cannot be made here.");

            Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => BookkeepingFile.Open(path)));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void RefusesBooksThatWereChangedBehindTheProgramsBack()
    {
        var path = CreateAndClose(_folder, file => file.BookWithReceipt(PurchaseWithVat()));

        // Another tool removes the file's own protection and adds a voucher that does not balance.
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, """
                BEGIN;
                DROP TRIGGER voucher_lines_balance;
                INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL);
                INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -90, NULL, NULL, NULL);
                INSERT INTO voucher VALUES (1, 2, '2026-04-01', 'Obalans', NULL, '2026-04-01');
                COMMIT;
                """);
        }

        var error = Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(path));

        Assert.Equal(BookkeepingFileErrorKind.InvalidBooks, error.Kind);
        Assert.Equal(2, error.BrokenRule?.VoucherNumber);
    }

    [Fact]
    public void NoNewFileBackupOrRestoreOverwritesAFile()
    {
        var existing = _folder.File("finns" + BookkeepingFile.Extension);
        File.WriteAllText(existing, "viktigt");
        using var file = CreateFile(_folder);
        var copy = _folder.File("kopia" + BackupFolder.Extension);
        file.BackupTo(copy);

        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => CreateFile(existing)));
        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => file.BackupTo(existing)));
        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => file.BackupTo(file.Path)));
        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => BookkeepingFile.Restore(copy, existing)));

        Assert.Equal("viktigt", File.ReadAllText(existing));
    }

    [Fact]
    public void ReportsAFolderWhereNoFileCanBeMade()
    {
        var path = System.IO.Path.Combine(_folder.Path, "saknas", "bolaget" + BookkeepingFile.Extension);

        Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => CreateFile(path)));
    }

    [Fact]
    public void ReportsAFileThatCannotBeWrittenAndLeavesNoHalfMadeFile()
    {
        // A folder where SQLite keeps the journal stops the writing after the file is made. Unlike a
        // write-protected file, it stops root too.
        var path = _folder.File("ny" + BookkeepingFile.Extension);
        var backup = _folder.File("backup" + BookkeepingFile.Extension);
        Directory.CreateDirectory(path + "-journal");
        Directory.CreateDirectory(backup + "-journal");
        using var file = CreateFile(_folder);

        Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => CreateFile(path)));
        Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => file.BackupTo(backup)));

        Assert.False(File.Exists(path));
        Assert.False(File.Exists(backup));
    }

    [Fact]
    public void ReportsAMissingFile()
    {
        Assert.Equal(BookkeepingFileErrorKind.NotFound, ErrorKindOf(() => BookkeepingFile.Open(_folder.File("saknas" + BookkeepingFile.Extension))));
    }

    [Fact]
    public void LeavesNoFileBehindWhenTheSettingsAreWrong()
    {
        var path = _folder.File("fel" + BookkeepingFile.Extension);
        var wrong = Settings() with { PaymentMethods = [new PaymentMethod("Kassa", "1000")] };

        Assert.Throws<ArgumentException>(() => BookkeepingFile.Create(path, wrong, Accounts(), Year2026()));

        Assert.False(File.Exists(path));
    }

    private static bool CanWrite(string path)
    {
        try
        {
            File.Open(path, FileMode.Open, FileAccess.Write).Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
