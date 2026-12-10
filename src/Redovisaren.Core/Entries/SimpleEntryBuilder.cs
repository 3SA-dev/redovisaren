using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Entries;

/// <summary>Why a simple entry cannot be turned into a voucher. The user interface shows Swedish text.</summary>
public enum EntryErrorKind
{
    ZeroAmount,

    /// <summary>For example a sale with the code for purchases.</summary>
    VatCodeDoesNotMatchDirection,

    /// <summary>The VAT rate table has no rate for the date.</summary>
    NoVatRateForDate,

    /// <summary>A given VAT amount is only allowed for domestic purchases and sales.</summary>
    VatAmountNotAllowed,

    /// <summary>A given VAT amount must have the same sign as the amount and be smaller than it.</summary>
    VatAmountOutOfRange,
}

public sealed record EntryResult
{
    private EntryResult(VoucherDraft? draft, EntryErrorKind? error)
    {
        Draft = draft;
        Error = error;
    }

    public VoucherDraft? Draft { get; }

    public EntryErrorKind? Error { get; }

    public bool Succeeded => Draft is not null;

    internal static EntryResult Built(VoucherDraft draft) => new(draft, null);

    internal static EntryResult Failed(EntryErrorKind error) => new(null, error);
}

/// <summary>Turns a <see cref="SimpleEntry"/> into balanced voucher lines with VAT.</summary>
public static class SimpleEntryBuilder
{
    public static EntryResult Build(SimpleEntry entry, VatAccounts vatAccounts, VatRateTable rates)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(vatAccounts);
        ArgumentNullException.ThrowIfNull(rates);

        if (entry.Amount.IsZero)
        {
            return EntryResult.Failed(EntryErrorKind.ZeroAmount);
        }

        var directionMatches = entry.VatCode switch
        {
            VatCode.None => true,
            VatCode.DomesticPurchase or VatCode.ForeignServicePurchase => entry.Direction == EntryDirection.Expense,
            VatCode.DomesticSale => entry.Direction == EntryDirection.Income,
            _ => false,
        };
        if (!directionMatches)
        {
            return EntryResult.Failed(EntryErrorKind.VatCodeDoesNotMatchDirection);
        }

        if (entry.VatAmount is not null && entry.VatCode is not (VatCode.DomesticPurchase or VatCode.DomesticSale))
        {
            return EntryResult.Failed(EntryErrorKind.VatAmountNotAllowed);
        }

        if (entry.VatCode == VatCode.None)
        {
            return EntryResult.Built(Draft(entry, MoveMoney(entry, entry.Amount)));
        }

        if (!rates.TryGetPercent(entry.RateKind, entry.Date, out var percent))
        {
            return EntryResult.Failed(EntryErrorKind.NoVatRateForDate);
        }

        return entry.VatCode switch
        {
            VatCode.DomesticPurchase or VatCode.DomesticSale => BuildDomestic(entry, vatAccounts, percent),
            VatCode.ForeignServicePurchase => EntryResult.Built(BuildForeignService(entry, vatAccounts, percent)),
            _ => EntryResult.Failed(EntryErrorKind.VatCodeDoesNotMatchDirection),
        };
    }

    /// <summary>VAT included in a gross amount: gross × p / (100 + p), rounded to cents.</summary>
    internal static Money VatIncludedIn(Money gross, decimal percent) =>
        Rounding.ToCents(gross.ToEuros() * percent / (100m + percent));

    /// <summary>VAT on top of a net amount: net × p / 100, rounded to cents.</summary>
    internal static Money VatOnTopOf(Money net, decimal percent) =>
        Rounding.ToCents(net.ToEuros() * percent / 100m);

    private static EntryResult BuildDomestic(SimpleEntry entry, VatAccounts vatAccounts, decimal percent)
    {
        var vat = entry.VatAmount ?? VatIncludedIn(entry.Amount, percent);
        var sameSign = vat.IsZero || vat.IsNegative == entry.Amount.IsNegative;
        if (!sameSign || vat.Abs() >= entry.Amount.Abs())
        {
            return EntryResult.Failed(EntryErrorKind.VatAmountOutOfRange);
        }

        var net = entry.Amount - vat;
        var expense = entry.Direction == EntryDirection.Expense;

        // Expense: the cost and the deductible VAT are debits, the payment a credit.
        // Income: the payment is a debit, the income and the VAT owed are credits.
        var sign = expense ? 1 : -1;
        var vatAccount = expense ? vatAccounts.InputVatAccount : vatAccounts.OutputVatAccount;
        var vatRole = expense ? VatLineRole.InputVat : VatLineRole.OutputVat;

        var lines = new List<VoucherLine>
        {
            new(entry.AccountNumber, Signed(net, sign), new VatTag(entry.VatCode, percent, VatLineRole.Base)),
        };
        if (!vat.IsZero)
        {
            lines.Add(new VoucherLine(vatAccount, Signed(vat, sign), new VatTag(entry.VatCode, percent, vatRole)));
        }

        lines.Add(new VoucherLine(entry.CounterAccountNumber, Signed(entry.Amount, -sign)));
        return EntryResult.Built(Draft(entry, lines));
    }

    private static VoucherDraft BuildForeignService(SimpleEntry entry, VatAccounts vatAccounts, decimal percent)
    {
        // Reverse charge: the invoice amount is the cost; the company owes VAT on it and deducts the
        // same VAT, so the two VAT lines cancel out but both are declared (docs/regler.md).
        var vat = VatOnTopOf(entry.Amount, percent);
        var lines = MoveMoney(entry, entry.Amount, new VatTag(VatCode.ForeignServicePurchase, percent, VatLineRole.Base));
        if (!vat.IsZero)
        {
            lines.Add(new VoucherLine(vatAccounts.InputVatAccount, vat, new VatTag(VatCode.ForeignServicePurchase, percent, VatLineRole.InputVat)));
            lines.Add(new VoucherLine(vatAccounts.OutputVatAccount, vat.Negate(), new VatTag(VatCode.ForeignServicePurchase, percent, VatLineRole.OutputVat)));
        }

        return Draft(entry, lines);
    }

    /// <summary>The account line and the counter line, without any VAT line.</summary>
    private static List<VoucherLine> MoveMoney(SimpleEntry entry, Money amount, VatTag? baseTag = null)
    {
        var sign = entry.Direction == EntryDirection.Expense ? 1 : -1;
        return
        [
            new VoucherLine(entry.AccountNumber, Signed(amount, sign), baseTag),
            new VoucherLine(entry.CounterAccountNumber, Signed(amount, -sign)),
        ];
    }

    private static Money Signed(Money amount, int sign) => sign >= 0 ? amount : amount.Negate();

    private static VoucherDraft Draft(SimpleEntry entry, IEnumerable<VoucherLine> lines) =>
        new(entry.Date, entry.Description, lines);
}
