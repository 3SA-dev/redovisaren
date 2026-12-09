using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using static Redovisaren.Storage.Tests.TestFiles;

namespace Redovisaren.Storage.Tests;

public sealed class BookkeepingFileTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ReopensWithExactlyTheBooksThatWereWritten()
    {
        string path;
        IReadOnlyList<Voucher> written;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            Assert.Empty(file.SetOpeningBalances(Year2026, new Dictionary<string, Money> { [Bank] = new(50_000), [OwnerLoan] = new(-50_000) }));
            Assert.True(file.Book(Year2026, PurchaseWithVat()).Succeeded);
            Assert.True(file.BookCorrection(Year2026, 1, new DateOnly(2026, 3, 16), "Rättelse av ver. 1").Succeeded);
            written = file.Ledger(Year2026).Vouchers;
        }

        using var reopened = BookkeepingFile.Open(path);
        var ledger = reopened.Ledger(Year2026);

        Assert.Equal(written, ledger.Vouchers, VoucherComparer.Instance);
        Assert.Equal(new Money(50_000), ledger.OpeningBalances[Bank]);
        Assert.Equal(Settings().CompanyName, reopened.Settings.CompanyName);
        Assert.Equal(Settings().PaymentMethods, reopened.Settings.PaymentMethods);
        Assert.Equal(Accounts().Select(a => a.Number).Order(StringComparer.Ordinal), reopened.Chart.Accounts.Select(a => a.Number));
    }

    [Fact]
    public void NumberingContinuesAfterReopening()
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            file.Book(Year2026, PurchaseWithVat());
        }

        using var reopened = BookkeepingFile.Open(path);
        var second = reopened.Book(Year2026, PurchaseWithVat());

        Assert.Equal(2, second.Voucher!.Number);
    }

    [Fact]
    public void ARefusedVoucherLeavesNothingInTheFile()
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            var unbalanced = new VoucherDraft(new(2026, 3, 1), "Obalans",
                [new VoucherLine(OfficeSupplies, new Money(100)), new VoucherLine(OwnerLoan, new Money(-99))]);
            Assert.False(file.Book(Year2026, unbalanced).Succeeded);
        }

        using var reopened = BookkeepingFile.Open(path);
        Assert.Empty(reopened.Ledger(Year2026).Vouchers);
    }

    [Theory]
    [InlineData("UPDATE voucher SET description = 'Ändrad'")]
    [InlineData("DELETE FROM voucher")]
    [InlineData("UPDATE voucher_line SET amount_cents = amount_cents + 1")]
    [InlineData("DELETE FROM voucher_line")]
    [InlineData("INSERT INTO voucher_line VALUES (1, 1, 99, '7600', 100, NULL, NULL, NULL)")]
    [InlineData("INSERT INTO voucher VALUES (1, 5, '2026-03-01', 'Lucka', NULL, 2, '2026-03-01')")]
    [InlineData("DELETE FROM voucher_attachment")]
    [InlineData("DELETE FROM attachment")]
    [InlineData("UPDATE attachment SET data = x'00'")]
    public void TheFileItselfRefusesToChangeBookedVouchers(string sql)
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            var receipt = file.AddAttachment("kvitto.jpg", "image/jpeg", [1, 2, 3]);
            file.Book(Year2026, PurchaseWithVat(), [receipt.Attachment.Id]);
        }

        using var raw = RawConnection(path);
        Assert.Throws<SqliteException>(() => RawExecute(raw, sql));
    }

    [Fact]
    public void ALockedYearStaysLockedAndTakesNoVouchers()
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            file.Book(Year2026, PurchaseWithVat());
            file.LockFiscalYear(Year2026);
            Assert.False(file.Book(Year2026, PurchaseWithVat()).Succeeded);
        }

        using (var raw = RawConnection(path))
        {
            Assert.Throws<SqliteException>(() => RawExecute(raw, "UPDATE fiscal_year SET is_locked = 0"));
            Assert.Throws<SqliteException>(() => RawExecute(raw, "INSERT INTO voucher VALUES (1, 2, '2026-05-01', 'Sent', NULL, 2, '2026-05-01')"));
        }

        using var reopened = BookkeepingFile.Open(path);
        Assert.True(reopened.Ledger(Year2026).FiscalYear.IsLocked);
    }

    [Fact]
    public void AFileCanOnlyBeOpenInOnePlaceAtATime()
    {
        using var file = CreateFile(_folder);

        var error = Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(file.Path));
        Assert.Equal(BookkeepingFileErrorKind.InUse, error.Kind);
    }

    [Fact]
    public void RefusesAFileThatIsNotABookkeepingFile()
    {
        var text = _folder.File("anteckningar.redovisaren");
        File.WriteAllText(text, "Det här är ingen bokföring.");
        var otherDatabase = _folder.File("annan.db");
        using (var raw = RawConnection(otherDatabase))
        {
            RawExecute(raw, "CREATE TABLE t (x INTEGER)");
        }

        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(text)).Kind);
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(otherDatabase)).Kind);
    }

    [Fact]
    public void RefusesBooksThatWereChangedBehindTheProgramsBack()
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            file.Book(Year2026, PurchaseWithVat());
        }

        // A new voucher in the right sequence, but one that does not balance.
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, """
                INSERT INTO voucher VALUES (1, 2, '2026-04-01', 'Obalans', NULL, 2, '2026-04-01');
                INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL);
                INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -90, NULL, NULL, NULL);
                """);
        }

        var error = Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(path));
        Assert.Equal(BookkeepingFileErrorKind.InvalidBooks, error.Kind);
    }

    [Fact]
    public void NeverOverwritesAnExistingFile()
    {
        var path = _folder.File("finns.redovisaren");
        File.WriteAllText(path, "viktigt");

        var error = Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Create(path, Settings(), Accounts(), Year2026));

        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, error.Kind);
        Assert.Equal("viktigt", File.ReadAllText(path));
    }

    [Fact]
    public void ReportsAMissingFile()
    {
        var error = Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(_folder.File("saknas.redovisaren")));
        Assert.Equal(BookkeepingFileErrorKind.NotFound, error.Kind);
    }

    [Fact]
    public void LeavesNoFileBehindWhenTheSettingsAreWrong()
    {
        var path = _folder.File("fel.redovisaren");
        var wrong = Settings() with { PaymentMethods = [new PaymentMethod("Kassa", "1000")] };

        Assert.Throws<ArgumentException>(() => BookkeepingFile.Create(path, wrong, Accounts(), Year2026));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ReceiptsWaitInTheInboxUntilTheyAreBooked()
    {
        using var file = CreateFile(_folder);
        var receipt = file.AddAttachment("kvitto.pdf", "application/pdf", [10, 20, 30]);
        Assert.Equal([receipt.Attachment.Id], file.Inbox().Select(a => a.Id));

        file.Book(Year2026, PurchaseWithVat(), [receipt.Attachment.Id]);

        Assert.Empty(file.Inbox());
        var attached = Assert.Single(file.AttachmentsOf(Year2026, 1));
        Assert.Equal(new VoucherReference(Year2026.Start, 1), attached.Voucher);
        Assert.Equal([10, 20, 30], file.ReadAttachment(attached.Id));
    }

    [Fact]
    public void TheSameReceiptIsStoredOnlyOnceAndPointsToItsVoucher()
    {
        using var file = CreateFile(_folder);
        var first = file.AddAttachment("kvitto.jpg", "image/jpeg", [1, 2, 3]);
        file.Book(Year2026, PurchaseWithVat(), [first.Attachment.Id]);

        var again = file.AddAttachment("samma-kvitto.jpg", "image/jpeg", [1, 2, 3]);

        Assert.True(again.AlreadyExisted);
        Assert.Equal(first.Attachment.Id, again.Attachment.Id);
        Assert.Equal(new VoucherReference(Year2026.Start, 1), again.Attachment.Voucher);
    }

    [Fact]
    public void AReceiptCanBeRemovedFromTheInboxButNotFromAVoucher()
    {
        using var file = CreateFile(_folder);
        var stray = file.AddAttachment("fel-bild.jpg", "image/jpeg", [9]);
        var receipt = file.AddAttachment("kvitto.jpg", "image/jpeg", [1]);
        file.Book(Year2026, PurchaseWithVat(), [receipt.Attachment.Id]);

        file.RemoveFromInbox(stray.Attachment.Id);

        Assert.Null(file.FindAttachment(stray.Attachment.Id));
        Assert.Throws<InvalidOperationException>(() => file.RemoveFromInbox(receipt.Attachment.Id));
    }

    [Fact]
    public void ABackupIsACompleteFileThatOpens()
    {
        using var file = CreateFile(_folder);
        file.Book(Year2026, PurchaseWithVat());
        var backup = _folder.File("backup.redovisaren");

        file.BackupTo(backup);

        using var copy = BookkeepingFile.Open(backup);
        Assert.Equal(file.Ledger(Year2026).Vouchers, copy.Ledger(Year2026).Vouchers, VoucherComparer.Instance);
    }

    [Fact]
    public void AnInactiveAccountKeepsItsOldVouchersButTakesNoNewOnes()
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            file.AddAccount(new Account("7700", "Programvara", AccountType.Expense));
            var draft = new VoucherDraft(new(2026, 2, 1), "Program", [new VoucherLine("7700", new Money(500)), new VoucherLine(OwnerLoan, new Money(-500))]);
            Assert.True(file.Book(Year2026, draft).Succeeded);

            file.UpdateAccount("7700", "Programvara (gammalt)", isActive: false);

            Assert.False(file.Book(Year2026, draft).Succeeded);
        }

        using var reopened = BookkeepingFile.Open(path);
        Assert.Equal(new Money(500), reopened.Ledger(Year2026).Balance("7700"));
    }

    [Fact]
    public void ChangedSettingsAreKept()
    {
        string path;
        using (var file = CreateFile(_folder))
        {
            path = file.Path;
            file.UpdateSettings(Settings() with { PaymentMethods = [new PaymentMethod("Betalt privat", OwnerLoan)] });
        }

        using var reopened = BookkeepingFile.Open(path);
        Assert.Equal([new PaymentMethod("Betalt privat", OwnerLoan)], reopened.Settings.PaymentMethods);
    }

    /// <summary>Compares booked vouchers by content, line by line.</summary>
    private sealed class VoucherComparer : IEqualityComparer<Voucher>
    {
        public static readonly VoucherComparer Instance = new();

        public bool Equals(Voucher? x, Voucher? y) =>
            x is not null && y is not null
            && x.Number == y.Number && x.Date == y.Date && x.Description == y.Description && x.CorrectsNumber == y.CorrectsNumber
            && x.Lines.SequenceEqual(y.Lines);

        public int GetHashCode(Voucher obj) => obj.Number;
    }
}
