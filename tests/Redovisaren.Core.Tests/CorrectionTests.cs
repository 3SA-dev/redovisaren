using Redovisaren.Core.Accounting;
using static Redovisaren.Core.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class CorrectionTests
{
    [Fact]
    public void CorrectionReversesTheVoucherAndLeavesTheOriginalAsItWas()
    {
        var ledger = NewLedger();
        var original = BookOrFail(ledger, Purchase(12.55m));

        var result = ledger.BookCorrection(original.Number, new DateOnly(2026, 3, 20), "Rättelse av ver. 1");

        Assert.True(result.Succeeded);
        Assert.Equal(original.Number, result.Voucher!.CorrectsNumber);
        Assert.Same(original, ledger.Vouchers[0]);
        Assert.All(ledger.Balances().Values, balance => Assert.True(balance.IsZero));
    }

    [Fact]
    public void ACorrectionIsDatedLikeTheVoucherItCorrectsSoThatItIsInTheSameVatPeriod()
    {
        var ledger = NewLedger();
        var original = BookOrFail(ledger, Purchase(5m, date: new DateOnly(2026, 2, 27)));

        Assert.Equal(new DateOnly(2026, 2, 27), original.CorrectionDate);
    }

    [Fact]
    public void AVoucherCanOnlyBeCorrectedOnce()
    {
        var ledger = NewLedger();
        var original = BookOrFail(ledger, Purchase(5m));
        Assert.True(ledger.BookCorrection(original.Number, new(2026, 4, 1), "Rättelse").Succeeded);

        var again = ledger.BookCorrection(original.Number, new(2026, 4, 2), "Rättelse igen");

        Assert.Contains(again.Errors, e => e.Kind == VoucherErrorKind.VoucherAlreadyCorrected);
        Assert.Equal(2, ledger.Vouchers.Count);
    }

    [Fact]
    public void FindsTheCorrectionOfAVoucher()
    {
        var ledger = NewLedger();
        var corrected = BookOrFail(ledger, Purchase(5m));
        var other = BookOrFail(ledger, Purchase(7m));
        Assert.Null(ledger.CorrectionOf(corrected.Number));

        var correction = ledger.BookCorrection(corrected.Number, new(2026, 4, 1), "Rättelse").Voucher;

        Assert.Same(correction, ledger.CorrectionOf(corrected.Number));
        Assert.Null(ledger.CorrectionOf(other.Number));
        Assert.Null(ledger.CorrectionOf(correction!.Number));
    }

    [Fact]
    public void PairsTheVouchersOfAChainOfCorrectionsFromItsFirstVoucher()
    {
        var ledger = NewLedger();
        BookOrFail(ledger, Purchase(5m));
        Assert.Equal<int?>([null], Counterparts(ledger));

        CorrectOrFail(ledger, 1, new(2026, 4, 1));
        Assert.Equal<int?>([2, 1], Counterparts(ledger));

        CorrectOrFail(ledger, 2, new(2026, 4, 2));
        Assert.Equal<int?>([2, 1, null], Counterparts(ledger));

        CorrectOrFail(ledger, 3, new(2026, 4, 3));
        Assert.Equal<int?>([2, 1, 4, 3], Counterparts(ledger));
    }

    [Fact]
    public void TheTotalOfAVoucherAndOfItsCorrectionIsTheSumOfTheDebits()
    {
        var ledger = NewLedger();
        var receipt = BookOrFail(ledger, new VoucherDraft(new(2026, 3, 15), "Kontorsmaterial",
        [
            Line(OfficeSupplies, 10m),
            Line(InputVat, 2.55m),
            Line(OwnerLoan, -12.55m),
        ]));

        var correction = ledger.BookCorrection(receipt.Number, new(2026, 3, 20), "Rättelse").Voucher;

        Assert.Equal(Euros(12.55m), receipt.Total);
        Assert.Equal(Euros(12.55m), correction!.Total);
    }

    [Fact]
    public void CannotCorrectAVoucherThatDoesNotExist()
    {
        var result = NewLedger().BookCorrection(7, new(2026, 4, 1), "Rättelse");
        Assert.Contains(result.Errors, e => e.Kind == VoucherErrorKind.CorrectedVoucherNotFound);
    }

    [Fact]
    public void RefusesBooksWhereAVoucherIsCorrectedTwice()
    {
        var first = NewLedger();
        var original = BookOrFail(first, Purchase(5m));
        var correction = first.BookCorrection(original.Number, new(2026, 4, 1), "Rättelse").Voucher!;
        var secondCorrection = Voucher.Restore(3, new(2026, 4, 2), "Rättelse igen", correction.Lines, original.Number);

        var error = Assert.Throws<InvalidBooksException>(() => new Ledger(Year2026(), Chart(), [original, correction, secondCorrection]));

        Assert.Equal(3, error.VoucherNumber);
        Assert.Equal(VoucherErrorKind.VoucherAlreadyCorrected, error.VoucherError?.Kind);
    }

    [Fact]
    public void RefusesBooksWhereACorrectionDoesNotReverseTheVoucherItCorrects()
    {
        var original = Voucher.Restore(1, new(2026, 3, 2), "Kontorsmaterial", Purchase(20m).Lines, null);
        var partialCorrection = Voucher.Restore(2, new(2026, 4, 1), "Rättelse", Purchase(-15m).Lines, original.Number);

        var error = Assert.Throws<InvalidBooksException>(() => new Ledger(Year2026(), Chart(), [original, partialCorrection]));

        Assert.Equal(2, error.VoucherNumber);
        Assert.Equal(VoucherErrorKind.CorrectionDoesNotReverse, error.VoucherError?.Kind);
    }

    /// <summary>The number of each voucher's counterpart, in number order.</summary>
    private static IEnumerable<int?> Counterparts(Ledger ledger) => ledger.Vouchers.Select(v => ledger.CounterpartOf(v.Number)?.Number);
}
