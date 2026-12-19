using static Redovisaren.Storage.Tests.TestFiles;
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
        var receipt = file.AddAttachment("kvitto.pdf", [10, 20, 30]);
        Assert.Equal([receipt.Attachment.Id], file.Inbox().Select(a => a.Id));

        file.Book(Year2026(), PurchaseWithVat(), [receipt.Attachment.Id]);

        Assert.Empty(file.Inbox());
        var attached = Assert.Single(file.AttachmentsOf(Year2026(), 1));
        Assert.Equal([new VoucherReference(Year2026().Start, 1)], attached.Vouchers);
        Assert.Equal([10, 20, 30], file.ReadAttachment(attached.Id));
    }

    [Fact]
    public void AReceiptFoundLaterCanBeLinkedToABookedVoucher()
    {
        using var file = CreateFile(_folder);
        var statement = file.AddAttachment("kontoutdrag.pdf", [1, 2, 3]).Attachment;
        file.Book(Year2026(), PurchaseWithVat(), [statement.Id]);
        var receipt = file.AddAttachment("kvitto.pdf", [4, 5, 6]);

        file.AttachToVoucher(Year2026(), 1, receipt.Attachment.Id);

        Assert.Empty(file.Inbox());
        Assert.Equal([statement.Id, receipt.Attachment.Id], file.AttachmentsOf(Year2026(), 1).Select(a => a.Id));
        Assert.Throws<ArgumentException>(() => file.AttachToVoucher(Year2026(), 1, receipt.Attachment.Id));
    }

    [Fact]
    public void TheSameReceiptIsStoredOnlyOnceAndPointsToItsVouchers()
    {
        using var file = CreateFile(_folder);
        var first = file.AddAttachment("kvitto.jpg", [1, 2, 3]);
        file.Book(Year2026(), PurchaseWithVat(), [first.Attachment.Id]);

        var again = file.AddAttachment("samma-kvitto.jpg", [1, 2, 3]);

        Assert.True(again.AlreadyExisted);
        Assert.Equal(first.Attachment.Id, again.Attachment.Id);
        Assert.Equal([new VoucherReference(Year2026().Start, 1)], again.Attachment.Vouchers);
    }

    [Fact]
    public void AReceiptCanBeBookedAgainAfterACorrection()
    {
        using var file = CreateFile(_folder);
        var receipt = file.AddAttachment("kvitto.jpg", [1, 2, 3]).Attachment;
        file.Book(Year2026(), PurchaseWithVat(), [receipt.Id]);
        file.BookCorrection(Year2026(), 1, new DateOnly(2026, 3, 20), "Rättelse av ver. 1: fel belopp");

        Assert.True(file.Book(Year2026(), PurchaseWithVat(), [receipt.Id]).Succeeded);

        Assert.Equal(receipt.Id, Assert.Single(file.AttachmentsOf(Year2026(), 3)).Id);
        Assert.Equal([1, 3], file.FindAttachment(receipt.Id)!.Vouchers.Select(v => v.Number));
        Assert.Empty(file.AttachmentsOf(Year2026(), 2));
    }

    [Fact]
    public void AReceiptCanBeRemovedFromTheInboxButNotFromAVoucher()
    {
        using var file = CreateFile(_folder);
        var stray = file.AddAttachment("fel-bild.jpg", [9]);
        var receipt = file.AddAttachment("kvitto.jpg", [1]);
        file.Book(Year2026(), PurchaseWithVat(), [receipt.Attachment.Id]);

        file.RemoveFromInbox(stray.Attachment.Id);

        Assert.Null(file.FindAttachment(stray.Attachment.Id));
        Assert.Throws<ArgumentException>(() => file.RemoveFromInbox(receipt.Attachment.Id));
        Assert.NotNull(file.FindAttachment(receipt.Attachment.Id));
    }
}
