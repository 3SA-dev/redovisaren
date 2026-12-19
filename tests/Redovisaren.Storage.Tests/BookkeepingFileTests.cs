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
    [InlineData("UPDATE voucher SET description = 'Ändrad'", "A booked voucher cannot be changed.")]
    [InlineData("DELETE FROM voucher", "A booked voucher cannot be removed.")]
    [InlineData("UPDATE voucher_line SET amount_cents = amount_cents + 1", "A booked voucher cannot be changed.")]
    [InlineData("DELETE FROM voucher_line", "A booked voucher cannot be changed.")]
    [InlineData("INSERT INTO voucher_line VALUES (1, 1, 99, '7600', 100, NULL, NULL, NULL)", "A booked voucher cannot get more lines.")]
    [InlineData("BEGIN; INSERT INTO voucher_line VALUES (1, 5, 1, '7600', 100, NULL, NULL, NULL); INSERT INTO voucher_line VALUES (1, 5, 2, '2330', -100, NULL, NULL, NULL); INSERT INTO voucher VALUES (1, 5, '2026-03-01', 'Lucka', NULL, '2026-03-01'); COMMIT;", "Voucher numbers must run without gaps.")]
    [InlineData("BEGIN; INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL); INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -90, NULL, NULL, NULL); INSERT INTO voucher VALUES (1, 2, '2026-03-01', 'Obalans', NULL, '2026-03-01'); COMMIT;", "A voucher needs at least two lines that balance.")]
    [InlineData("BEGIN; INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL); INSERT INTO voucher VALUES (1, 2, '2026-03-01', 'En rad', NULL, '2026-03-01'); COMMIT;", "A voucher needs at least two lines that balance.")]
    [InlineData("UPDATE fiscal_year SET end_date = '2026-12-30'", "The dates of a fiscal year with vouchers cannot change.")]
    [InlineData("DELETE FROM voucher_attachment", "The link between a voucher and its document cannot change.")]
    [InlineData("UPDATE voucher_attachment SET attachment_id = 99", "The link between a voucher and its document cannot change.")]
    [InlineData("DELETE FROM attachment", "A document that belongs to a voucher cannot be removed.")]
    [InlineData("UPDATE attachment SET data = x'00'", "A stored document cannot be changed.")]
    [InlineData("UPDATE account SET number = '7601' WHERE number = '7600'", "The number of a used account cannot change.")]
    [InlineData("UPDATE account SET type = 'Revenue' WHERE number = '7600'", "The type of a used account cannot change.")]
    [InlineData("UPDATE account SET type = 'Expense' WHERE number = '1910'", "The type of a used account cannot change.")]
    [InlineData("DELETE FROM account WHERE number = '7600'", "A used account cannot be removed.")]
    [InlineData("DELETE FROM account WHERE number = '1910'", "A used account cannot be removed.")]
    public void TheFileItselfRefusesChangesThatBreakTheBookkeepingRules(string sql, string rule)
    {
        // Account 7600 is on a line of the voucher, and account 1910 only has an opening balance.
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 100m), (OwnerLoan, -100m))));
            var receipt = file.AddDocument("kvitto.jpg", [1, 2, 3]);
            Assert.True(file.Book(Year2026(), PurchaseWithVat(), [receipt.Document.Id]).Succeeded);
        });

        using var raw = RawConnection(path);

        AssertFileRefuses(raw, sql, rule);
    }

    [Fact]
    public void ALockedYearStaysLockedAndTakesNoVouchersOrDocuments()
    {
        long receiptId = 0;
        var path = CreateAndClose(_folder, file =>
        {
            file.BookWithReceipt(PurchaseWithVat());
            file.LockFiscalYear(Year2026());
            receiptId = file.AddDocument("kvitto.pdf", [7]).Document.Id;

            Assert.Contains(file.Book(Year2026(), PurchaseWithVat(), [receiptId]).Errors, e => e.Kind == VoucherErrorKind.FiscalYearLocked);
            Assert.Throws<InvalidOperationException>(() => file.AttachToVoucher(Year2026(), 1, receiptId));
        });

        using (var raw = RawConnection(path))
        {
            AssertFileRefuses(raw, "UPDATE fiscal_year SET is_locked = 0", "A locked fiscal year cannot be unlocked.");
            AssertFileRefuses(
                raw,
                """
                BEGIN;
                INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL);
                INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -100, NULL, NULL, NULL);
                INSERT INTO voucher VALUES (1, 2, '2026-05-01', 'Sent', NULL, '2026-05-01');
                COMMIT;
                """,
                "The fiscal year is locked.");
            AssertFileRefuses(raw, $"INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES (1, 1, {receiptId})", "The fiscal year is locked.");
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.True(Assert.Single(reopened.FiscalYears()).IsLocked);
        Assert.Single(reopened.Ledger(Year2026()).Vouchers);
        Assert.Equal([receiptId], reopened.Inbox().Select(a => a.Id));
    }

    [Fact]
    public void TheOpeningBalancesOfALockedYearStayAsTheyWere()
    {
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 100m), (OwnerLoan, -100m))));
            file.LockFiscalYear(Year2026());

            var errors = file.SetOpeningBalances(Year2026(), Balances((Bank, 200m), (OwnerLoan, -200m)));
            Assert.Contains(errors, e => e.Kind == OpeningBalanceErrorKind.FiscalYearLocked);
        });

        using (var raw = RawConnection(path))
        {
            AssertFileRefuses(raw, "INSERT INTO opening_balance VALUES (1, '7600', 100)", "The fiscal year is locked.");
            AssertFileRefuses(raw, "UPDATE opening_balance SET amount_cents = -amount_cents", "The fiscal year is locked.");
            AssertFileRefuses(raw, "DELETE FROM opening_balance", "The fiscal year is locked.");
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(Euros(100m), reopened.Ledger(Year2026()).OpeningBalances[Bank]);
    }
}
