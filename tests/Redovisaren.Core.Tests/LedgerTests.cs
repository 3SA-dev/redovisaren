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

    /// <summary>The number of each voucher's counterpart, in number order.</summary>
    private static IEnumerable<int?> Counterparts(Ledger ledger) => ledger.Vouchers.Select(v => ledger.CounterpartOf(v.Number)?.Number);
}

public class OpeningBalanceTests
{
    [Fact]
    public void BalancesStartFromTheOpeningBalances()
    {
        var ledger = new Ledger(Year2026(), Chart(), openingBalances: Balances((Bank, 500m), (OwnerLoan, -500m)));
        ledger.Book(new VoucherDraft(new(2026, 2, 1), "Bankavgift", [Line(OfficeSupplies, 5m), Line(Bank, -5m)]));

        Assert.Equal(Euros(495m), ledger.Balance(Bank));
        Assert.Equal(Euros(-500m), ledger.Balance(OwnerLoan));
        Assert.True(Money.Sum(ledger.Balances().Values).IsZero);
    }

    [Fact]
    public void RefusesOpeningBalancesThatDoNotAddUpToZero()
    {
        var ledger = NewLedger();

        var errors = ledger.SetOpeningBalances(Balances((Bank, 500m), (OwnerLoan, -400m)));

        Assert.Contains(errors, e => e.Kind == OpeningBalanceErrorKind.Unbalanced && e.Difference == Euros(100m));
        Assert.Empty(ledger.OpeningBalances);
    }

    [Fact]
    public void OnlyBalanceSheetAccountsCarryOver()
    {
        var errors = NewLedger().SetOpeningBalances(Balances((Sales, -50m), (Bank, 50m)));

        Assert.Contains(errors, e => e is { Kind: OpeningBalanceErrorKind.NotABalanceSheetAccount, AccountNumber: Sales });
    }

    [Fact]
    public void AnAccountMadeInactiveKeepsItsBalanceButGetsNoNewOne()
    {
        var ledger = LedgerWithInactiveBank();

        Assert.Empty(ledger.SetOpeningBalances(Balances((Bank, 500m), (OwnerLoan, -500m))));
        var errors = ledger.SetOpeningBalances(Balances((Bank, 600m), (OwnerLoan, -600m)));

        Assert.Equal([new OpeningBalanceError(OpeningBalanceErrorKind.InactiveAccount, Bank)], errors);
        Assert.Equal(Euros(500m), ledger.OpeningBalances[Bank]);
    }

    [Fact]
    public void AZeroBalanceIsNoBalanceSoAnInactiveAccountCanLoseItsBalance()
    {
        var ledger = LedgerWithInactiveBank();

        Assert.Empty(ledger.SetOpeningBalances(Balances((Bank, 0m), (OwnerLoan, 0m))));
        Assert.Empty(ledger.OpeningBalances);
    }

    [Fact]
    public void OpeningBalancesCannotChangeInALockedYear()
    {
        var ledger = new Ledger(Year2026(locked: true), Chart());

        Assert.Contains(ledger.SetOpeningBalances(Balances((Bank, 1m), (OwnerLoan, -1m))), e => e.Kind == OpeningBalanceErrorKind.FiscalYearLocked);
        Assert.Empty(ledger.OpeningBalances);
    }

    [Fact]
    public void RefusesToOpenBooksWithUnbalancedOpeningBalances()
    {
        var error = Assert.Throws<InvalidBooksException>(() => new Ledger(Year2026(), Chart(), openingBalances: Balances((Bank, 1m))));

        Assert.Null(error.VoucherNumber);
        Assert.Equal(OpeningBalanceErrorKind.Unbalanced, error.OpeningBalanceError?.Kind);
    }

    /// <summary>Books where the bank account had an opening balance and has been made inactive since.</summary>
    private static Ledger LedgerWithInactiveBank()
    {
        var chart = new ChartOfAccounts(Accounts().Select(a => a.Number == Bank ? new Account(a.Number, a.Name, a.Type, isActive: false) : a));
        return new Ledger(Year2026(), chart, openingBalances: Balances((Bank, 500m), (OwnerLoan, -500m)));
    }
}
