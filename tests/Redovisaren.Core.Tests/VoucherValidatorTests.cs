using Redovisaren.Core.Accounting;
using static Redovisaren.Core.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class VoucherValidatorTests
{
    private static IReadOnlyList<VoucherError> Validate(VoucherDraft draft, bool locked = false) =>
        VoucherValidator.Validate(draft, Chart(), Year2026(locked));

    [Fact]
    public void AcceptsABalancedVoucher()
    {
        Assert.Empty(Validate(Purchase(12.55m)));
    }

    [Fact]
    public void RefusesAVoucherWhereDebitAndCreditDiffer()
    {
        var draft = new VoucherDraft(new(2026, 3, 1), "Obalans", [Line(OfficeSupplies, 10.00m), Line(OwnerLoan, -9.99m)]);

        var error = Assert.Single(Validate(draft));
        Assert.Equal(VoucherErrorKind.Unbalanced, error.Kind);
        Assert.Equal(Euros(0.01m), error.Difference);
    }

    [Fact]
    public void RefusesAVoucherWithASingleLine()
    {
        var draft = new VoucherDraft(new(2026, 3, 1), "En rad", [Line(OfficeSupplies, 10.00m)]);
        Assert.Contains(Validate(draft), e => e.Kind == VoucherErrorKind.TooFewLines);
    }

    [Fact]
    public void RefusesALineWithoutAmount()
    {
        var draft = new VoucherDraft(new(2026, 3, 1), "Noll", [Line(OfficeSupplies, 5m), Line(Bank, 0m), Line(OwnerLoan, -5m)]);

        var error = Assert.Single(Validate(draft));
        Assert.Equal(VoucherErrorKind.ZeroAmountLine, error.Kind);
        Assert.Equal(1, error.LineIndex);
    }

    [Fact]
    public void RefusesUnknownAndInactiveAccounts()
    {
        var draft = new VoucherDraft(new(2026, 3, 1), "Konton", [Line("4444", 5m), Line(RetiredAccount, 5m), Line(OwnerLoan, -10m)]);

        var errors = Validate(draft);
        Assert.Contains(errors, e => e is { Kind: VoucherErrorKind.UnknownAccount, AccountNumber: "4444" });
        Assert.Contains(errors, e => e is { Kind: VoucherErrorKind.InactiveAccount, AccountNumber: RetiredAccount });
    }

    [Fact]
    public void RefusesADateOutsideTheFiscalYear()
    {
        Assert.Contains(Validate(Purchase(5m, new DateOnly(2027, 1, 1))), e => e.Kind == VoucherErrorKind.DateOutsideFiscalYear);
    }

    [Fact]
    public void RefusesAnythingInALockedYear()
    {
        Assert.Contains(Validate(Purchase(5m), locked: true), e => e.Kind == VoucherErrorKind.FiscalYearLocked);
    }

    [Fact]
    public void RefusesAVoucherWithoutDescription()
    {
        Assert.Contains(Validate(Purchase(5m, description: "  ")), e => e.Kind == VoucherErrorKind.MissingDescription);
    }
}
