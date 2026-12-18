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
}
