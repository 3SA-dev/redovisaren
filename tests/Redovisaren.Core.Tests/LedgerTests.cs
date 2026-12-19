using Redovisaren.Core.Accounting;
using static Redovisaren.Core.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class LedgerTests
{
    [Fact]
    public void NumbersVouchersInBookingOrderWithoutGaps()
    {
        var ledger = NewLedger();
        var numbers = Enumerable.Range(1, 3).Select(i => BookOrFail(ledger, Purchase(i)).Number).ToList();

        Assert.Equal([1, 2, 3], numbers);
    }

    [Fact]
    public void ARefusedVoucherDoesNotUseUpANumber()
    {
        var ledger = NewLedger();
        BookOrFail(ledger, Purchase(1m));
        Assert.False(ledger.Book(new VoucherDraft(new(2026, 3, 1), "Obalans", [Line(OfficeSupplies, 1m), Line(OwnerLoan, -2m)])).Succeeded);
        var next = BookOrFail(ledger, Purchase(2m));

        Assert.Equal(2, next.Number);
        Assert.Equal(2, ledger.Vouchers.Count);
    }

    [Fact]
    public void DebitsAndCreditsOfAllAccountsAlwaysAddUpToZero()
    {
        var ledger = NewLedger();
        BookOrFail(ledger, Purchase(12.55m));
        BookOrFail(ledger, new VoucherDraft(new(2026, 6, 1), "Försäljning", [Line(Bank, 125.50m), Line(Sales, -100m), Line(OutputVat, -25.50m)]));
        BookOrFail(ledger, Purchase(3.20m));

        Assert.True(Money.Sum(ledger.Balances().Values).IsZero);
        Assert.Equal(Euros(-15.75m), ledger.Balance(OwnerLoan));
    }

    [Fact]
    public void ContinuesNumberingAfterVouchersReadFromDisk()
    {
        var first = NewLedger();
        BookOrFail(first, Purchase(1m));
        BookOrFail(first, Purchase(2m));

        var reopened = new Ledger(Year2026(), Chart(), first.Vouchers);
        var next = BookOrFail(reopened, Purchase(3m));

        Assert.Equal(3, next.Number);
    }

    [Fact]
    public void RefusesBooksWithAGapInTheNumbers()
    {
        var gap = new[]
        {
            Voucher.Restore(1, new(2026, 1, 5), "Ett", Purchase(1m).Lines, null),
            Voucher.Restore(3, new(2026, 1, 6), "Tre", Purchase(1m).Lines, null),
        };

        var error = Assert.Throws<InvalidBooksException>(() => new Ledger(Year2026(), Chart(), gap));

        Assert.Equal(3, error.VoucherNumber);
        Assert.Equal(VoucherErrorKind.NumberOutOfSequence, error.VoucherError?.Kind);
    }

    [Fact]
    public void RefusesBooksWithAnUnbalancedVoucher()
    {
        var unbalanced = new[] { Voucher.Restore(1, new(2026, 1, 5), "Obalans", [Line(OfficeSupplies, 1m), Line(OwnerLoan, -2m)], null) };

        var error = Assert.Throws<InvalidBooksException>(() => new Ledger(Year2026(), Chart(), unbalanced));

        Assert.Equal(1, error.VoucherNumber);
        Assert.Equal(VoucherErrorKind.Unbalanced, error.VoucherError?.Kind);
    }

    [Fact]
    public void OldVouchersOnAnAccountMadeInactiveSinceStayAndCanBeCorrected()
    {
        var old = new[] { Voucher.Restore(1, new(2026, 1, 5), "Gammalt", [Line(RetiredAccount, 1m), Line(OwnerLoan, -1m)], null) };

        var ledger = new Ledger(Year2026(), Chart(), old);

        Assert.Equal(Euros(1m), ledger.Balance(RetiredAccount));
        Assert.Contains(ledger.Book(new VoucherDraft(new(2026, 2, 1), "Nytt", [Line(RetiredAccount, 1m), Line(OwnerLoan, -1m)])).Errors,
            e => e is { Kind: VoucherErrorKind.InactiveAccount, AccountNumber: RetiredAccount });
        Assert.True(ledger.BookCorrection(1, new(2026, 4, 1), "Rättelse").Succeeded);
        Assert.Equal(Money.Zero, ledger.Balance(RetiredAccount));
    }

    [Fact]
    public void ALockedYearKeepsItsVouchersButTakesNoNewOnesOrCorrections()
    {
        var first = NewLedger();
        var booked = BookOrFail(first, Purchase(5m));

        var locked = new Ledger(Year2026(locked: true), Chart(), first.Vouchers);

        Assert.Same(booked, Assert.Single(locked.Vouchers));
        Assert.Contains(locked.Book(Purchase(1m)).Errors, e => e.Kind == VoucherErrorKind.FiscalYearLocked);
        Assert.Contains(locked.BookCorrection(booked.Number, new(2026, 5, 1), "Rättelse").Errors, e => e.Kind == VoucherErrorKind.FiscalYearLocked);
        Assert.Single(locked.Vouchers);
    }
}
