using Redovisaren.Core.Accounting;
using static Redovisaren.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class OpeningBalanceTests
{
    [Fact]
    public void BalancesStartFromTheOpeningBalances()
    {
        var ledger = new Ledger(Year2026(), Chart(), openingBalances: Balances((Bank, 500m), (OwnerLoan, -500m)));
        BookOrFail(ledger, new VoucherDraft(new(2026, 2, 1), "Bankavgift", [Line(OfficeSupplies, 5m), Line(Bank, -5m)]));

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
    public void BalancesAreTypedForTheActiveBalanceSheetAccountsAndForAnInactiveOneThatHasABalance()
    {
        var withBalance = LedgerWithInactiveBank();
        var withoutBalance = new Ledger(Year2026(), withBalance.Chart);

        Assert.Equal([InputVat, Bank, OwnerLoan, OutputVat], withBalance.OpeningBalanceAccounts().Select(account => account.Number));
        Assert.Equal([InputVat, OwnerLoan, OutputVat], withoutBalance.OpeningBalanceAccounts().Select(account => account.Number));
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
