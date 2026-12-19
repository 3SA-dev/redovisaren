using Microsoft.Data.Sqlite;
using Redovisaren.Core.Accounting;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class BookkeepingFileTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ReopensWithExactlyTheBooksThatWereWritten()
    {
        IReadOnlyList<Voucher> written = [];
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 500m), (OwnerLoan, -500m))));
            Assert.True(file.BookWithReceipt(PurchaseWithVat()).Succeeded);
            Assert.True(file.BookCorrection(Year2026(), 1, new DateOnly(2026, 3, 16), "Rättelse av ver. 1").Succeeded);
            written = file.Ledger(Year2026()).Vouchers;
        });

        using var reopened = BookkeepingFile.Open(path);
        var ledger = reopened.Ledger(Year2026());

        Assert.Equal(2, written.Count);
        Assert.Equivalent(written, ledger.Vouchers, strict: true);
        Assert.Equal(Euros(500m), ledger.OpeningBalances[Bank]);
        Assert.Equivalent(Settings(), reopened.Settings(), strict: true);
        Assert.Equivalent(Accounts(), reopened.Chart().Accounts, strict: true);
        Assert.Equal([Year2026()], reopened.FiscalYears());
    }

    [Fact]
    public void NumberingContinuesAfterReopening()
    {
        var path = CreateAndClose(_folder, file => file.BookWithReceipt(PurchaseWithVat()));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(2, reopened.BookWithReceipt(PurchaseWithVat()).Voucher!.Number);
    }

    [Fact]
    public void ARefusedVoucherLeavesNothingInTheFile()
    {
        var path = CreateAndClose(_folder, file => Assert.False(file.BookWithReceipt(Unbalanced()).Succeeded));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Empty(reopened.Ledger(Year2026()).Vouchers);

        // The receipt was stored before the booking, and it waits in the inbox without a link.
        Assert.Single(reopened.Inbox());
    }

    [Theory]
    [InlineData("UPDATE voucher SET description = 'Ändrad'")]
    [InlineData("DELETE FROM voucher")]
    [InlineData("UPDATE voucher_line SET amount_cents = amount_cents + 1")]
    [InlineData("DELETE FROM voucher_line")]
    [InlineData("INSERT INTO voucher_line VALUES (1, 1, 99, '7600', 100, NULL, NULL, NULL)")]
    [InlineData("INSERT INTO voucher VALUES (1, 5, '2026-03-01', 'Lucka', NULL, '2026-03-01')")]
    [InlineData("BEGIN; INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL); INSERT INTO voucher VALUES (1, 2, '2026-03-01', 'Obalans', NULL, '2026-03-01'); COMMIT;")]
    [InlineData("DELETE FROM voucher_attachment")]
    [InlineData("DELETE FROM attachment")]
    [InlineData("UPDATE attachment SET data = x'00'")]
    [InlineData("UPDATE account SET number = '7601' WHERE number = '7600'")]
    [InlineData("UPDATE account SET type = 'Revenue' WHERE number = '7600'")]
    [InlineData("UPDATE account SET type = 'Expense' WHERE number = '1910'")]
    [InlineData("DELETE FROM account WHERE number = '7600'")]
    [InlineData("DELETE FROM account WHERE number = '1910'")]
    public void TheFileItselfRefusesChangesThatBreakTheBookkeepingRules(string sql)
    {
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 100m), (OwnerLoan, -100m))));
            var receipt = file.AddAttachment("kvitto.jpg", [1, 2, 3]);
            Assert.True(file.Book(Year2026(), PurchaseWithVat(), [receipt.Attachment.Id]).Succeeded);
        });

        using var raw = RawConnection(path);

        Assert.Throws<SqliteException>(() => RawExecute(raw, sql));
    }

    [Fact]
    public void ALockedYearStaysLockedAndTakesNoVouchersOrDocuments()
    {
        long receiptId = 0;
        var path = CreateAndClose(_folder, file =>
        {
            file.BookWithReceipt(PurchaseWithVat());
            file.LockFiscalYear(Year2026());
            receiptId = file.AddAttachment("kvitto.pdf", [7]).Attachment.Id;

            Assert.Contains(file.Book(Year2026(), PurchaseWithVat(), [receiptId]).Errors, e => e.Kind == VoucherErrorKind.FiscalYearLocked);
            Assert.Throws<InvalidOperationException>(() => file.AttachToVoucher(Year2026(), 1, receiptId));
        });

        using (var raw = RawConnection(path))
        {
            Assert.Throws<SqliteException>(() => RawExecute(raw, "UPDATE fiscal_year SET is_locked = 0"));
            Assert.Throws<SqliteException>(() => RawExecute(raw, """
                BEGIN;
                INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL);
                INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -100, NULL, NULL, NULL);
                INSERT INTO voucher VALUES (1, 2, '2026-05-01', 'Sent', NULL, '2026-05-01');
                COMMIT;
                """));
            Assert.Throws<SqliteException>(() => RawExecute(raw, $"INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES (1, 1, {receiptId})"));
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.True(Assert.Single(reopened.FiscalYears()).IsLocked);
        Assert.Single(reopened.Ledger(Year2026()).Vouchers);
        Assert.Equal([receiptId], reopened.Inbox().Select(a => a.Id));
    }
}
