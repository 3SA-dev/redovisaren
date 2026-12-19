using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class DocumentTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void RefusesAVoucherWithoutADocument()
    {
        var path = CreateAndClose(_folder, file => Assert.Throws<ArgumentException>(() => file.Book(Year2026(), PurchaseWithVat(), [])));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Empty(reopened.Ledger(Year2026()).Vouchers);
    }

    [Fact]
    public void ReceiptsWaitInTheInboxUntilTheyAreBooked()
    {
        using var file = CreateFile(_folder);
        var receipt = file.AddDocument("kvitto.pdf", [10, 20, 30]);
        Assert.Equal([receipt.Document.Id], file.Inbox().Select(a => a.Id));

        Booked(file.Book(Year2026(), PurchaseWithVat(), [receipt.Document.Id]));

        Assert.Empty(file.Inbox());
        var attached = Assert.Single(file.DocumentsOf(Year2026(), 1));
        Assert.Equal([new VoucherReference(Year2026().Start, 1)], attached.Vouchers);
        Assert.Equal([10, 20, 30], file.ReadDocument(attached.Id));
    }

    [Fact]
    public void AReceiptFoundLaterCanBeLinkedToABookedVoucher()
    {
        using var file = CreateFile(_folder);
        var statement = file.AddDocument("kontoutdrag.pdf", [1, 2, 3]).Document;
        Booked(file.Book(Year2026(), PurchaseWithVat(), [statement.Id]));
        var receipt = file.AddDocument("kvitto.pdf", [4, 5, 6]);

        file.AttachToVoucher(Year2026(), 1, receipt.Document.Id);

        Assert.Empty(file.Inbox());
        Assert.Equal([statement.Id, receipt.Document.Id], file.DocumentsOf(Year2026(), 1).Select(a => a.Id));
        Assert.Throws<ArgumentException>(() => file.AttachToVoucher(Year2026(), 1, receipt.Document.Id));
    }

    [Fact]
    public void TheSameReceiptIsStoredOnlyOnceAndPointsToItsVouchers()
    {
        using var file = CreateFile(_folder);
        var first = file.AddDocument("kvitto.jpg", [1, 2, 3]);
        Booked(file.Book(Year2026(), PurchaseWithVat(), [first.Document.Id]));

        var again = file.AddDocument("samma-kvitto.jpg", [1, 2, 3]);

        Assert.True(again.AlreadyExisted);
        Assert.Equal(first.Document.Id, again.Document.Id);
        Assert.Equal([new VoucherReference(Year2026().Start, 1)], again.Document.Vouchers);
    }

    [Fact]
    public void AReceiptCanBeBookedAgainAfterACorrection()
    {
        using var file = CreateFile(_folder);
        var receipt = file.AddDocument("kvitto.jpg", [1, 2, 3]).Document;
        Booked(file.Book(Year2026(), PurchaseWithVat(), [receipt.Id]));
        Booked(file.BookCorrection(Year2026(), 1, new DateOnly(2026, 3, 20), "Rättelse av ver. 1: fel belopp"));

        Booked(file.Book(Year2026(), PurchaseWithVat(), [receipt.Id]));

        Assert.Equal(receipt.Id, Assert.Single(file.DocumentsOf(Year2026(), 3)).Id);
        Assert.Equal([1, 3], file.FindDocument(receipt.Id)!.Vouchers.Select(v => v.Number));
        Assert.Empty(file.DocumentsOf(Year2026(), 2));
    }

    [Fact]
    public void ADocumentNamesOnlyItsVouchersInTheFiscalYearAskedFor()
    {
        var document = new DocumentInfo(
            1,
            "kvitto.pdf",
            "application/pdf",
            DateTimeOffset.UnixEpoch,
            [new VoucherReference(new DateOnly(2025, 1, 1), 7), new VoucherReference(Year2026().Start, 3)]);

        Assert.Equal([3], document.VoucherNumbersIn(Year2026()));
        Assert.True(document.BelongsTo(Year2026(), 3));
        Assert.False(document.BelongsTo(Year2026(), 7));
    }

    [Fact]
    public void AReceiptCanBeRemovedFromTheInboxButNotFromAVoucher()
    {
        using var file = CreateFile(_folder);
        var stray = file.AddDocument("fel-bild.jpg", [9]);
        var receipt = file.AddDocument("kvitto.jpg", [1]);
        Booked(file.Book(Year2026(), PurchaseWithVat(), [receipt.Document.Id]));

        file.RemoveFromInbox(stray.Document.Id);

        Assert.Null(file.FindDocument(stray.Document.Id));
        Assert.Throws<ArgumentException>(() => file.RemoveFromInbox(receipt.Document.Id));
        Assert.NotNull(file.FindDocument(receipt.Document.Id));
    }
}
