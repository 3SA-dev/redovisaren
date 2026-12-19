using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Entries;

/// <summary>Why a simple entry cannot be turned into a voucher. The user interface shows Swedish text.</summary>
public enum EntryErrorKind
{
    ZeroAmount,

    /// <summary>The account of the entry is not in the chart of accounts.</summary>
    UnknownAccount,

    /// <summary>For example the code for sales on a cost account (see <see cref="EntryVat.Fits"/>).</summary>
    VatCodeDoesNotFitAccount,

    /// <summary>The VAT rate table has no rate for the date.</summary>
    NoVatRateForDate,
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
    /// <param name="entry">The entry.</param>
    /// <param name="chart">The chart of accounts, whose type of the entry's account tells whether money goes out or comes in.</param>
    /// <param name="vatAccounts">The VAT accounts in the settings.</param>
    /// <param name="rates">The VAT rates.</param>
    public static EntryResult Build(SimpleEntry entry, ChartOfAccounts chart, VatAccounts vatAccounts, VatRateTable rates)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(vatAccounts);
        ArgumentNullException.ThrowIfNull(rates);

        if (entry.Amount.IsZero)
        {
            return EntryResult.Failed(EntryErrorKind.ZeroAmount);
        }

        if (!chart.TryGet(entry.AccountNumber, out var account))
        {
            return EntryResult.Failed(EntryErrorKind.UnknownAccount);
        }

        if (!EntryVat.Fits(entry.VatCode, account.Type))
        {
            return EntryResult.Failed(EntryErrorKind.VatCodeDoesNotFitAccount);
        }

        var direction = EntryDirections.For(account.Type);
        if (entry.VatCode == VatCode.None)
        {
            return EntryResult.Built(Draft(entry, [AccountLine(entry, direction, entry.Amount, vat: null), CounterLine(entry, direction)]));
        }

        if (!rates.TryGetPercent(entry.RateKind, entry.Date, out var percent))
        {
            return EntryResult.Failed(EntryErrorKind.NoVatRateForDate);
        }

        return EntryResult.Built(entry.VatCode == VatCode.ForeignServicePurchase
            ? BuildForeignService(entry, vatAccounts, percent)
            : BuildDomestic(entry, direction, vatAccounts, percent));
    }

    /// <summary>VAT included in a gross amount: gross × p / (100 + p), rounded to cents.</summary>
    private static Money VatIncludedIn(Money gross, decimal percent) =>
        Rounding.ToCents(gross.ToEuros() * percent / (100m + percent));

    /// <summary>VAT on top of a net amount: net × p / 100, rounded to cents.</summary>
    private static Money VatOnTopOf(Money net, decimal percent) =>
        Rounding.ToCents(net.ToEuros() * percent / 100m);

    private static VoucherDraft BuildDomestic(SimpleEntry entry, EntryDirection direction, VatAccounts vatAccounts, decimal percent)
    {
        var vat = VatIncludedIn(entry.Amount, percent);

        // Expense: the cost and the deductible VAT are debits, the payment a credit.
        // Income: the payment is a debit, the income and the VAT owed are credits.
        var vatRole = direction == EntryDirection.Expense ? VatLineRole.InputVat : VatLineRole.OutputVat;

        var lines = new List<VoucherLine> { AccountLine(entry, direction, entry.Amount - vat, new VatTag(entry.VatCode, percent, VatLineRole.Base)) };
        if (!vat.IsZero)
        {
            lines.Add(VatLine(vatAccounts, ForDirection(direction, vat), new VatTag(entry.VatCode, percent, vatRole)));
        }

        lines.Add(CounterLine(entry, direction));
        return Draft(entry, lines);
    }

    /// <summary>A service bought from abroad, which money always goes out for (see <see cref="EntryVat.Fits"/>).</summary>
    private static VoucherDraft BuildForeignService(SimpleEntry entry, VatAccounts vatAccounts, decimal percent)
    {
        // Reverse charge: the invoice amount is the cost; the company owes VAT on it and deducts the
        // same VAT, so the two VAT lines cancel out but both are declared (docs/regler.md).
        var vat = VatOnTopOf(entry.Amount, percent);
        var lines = new List<VoucherLine>
        {
            AccountLine(entry, EntryDirection.Expense, entry.Amount, new VatTag(VatCode.ForeignServicePurchase, percent, VatLineRole.Base)),
        };
        if (!vat.IsZero)
        {
            lines.Add(VatLine(vatAccounts, vat, new VatTag(VatCode.ForeignServicePurchase, percent, VatLineRole.InputVat)));
            lines.Add(VatLine(vatAccounts, -vat, new VatTag(VatCode.ForeignServicePurchase, percent, VatLineRole.OutputVat)));
        }

        lines.Add(CounterLine(entry, EntryDirection.Expense));
        return Draft(entry, lines);
    }

    /// <summary>The line on the cost or income account.</summary>
    private static VoucherLine AccountLine(SimpleEntry entry, EntryDirection direction, Money amount, VatTag? vat) =>
        new(entry.AccountNumber, ForDirection(direction, amount), vat);

    /// <summary>A line of VAT, on the VAT account of its role.</summary>
    private static VoucherLine VatLine(VatAccounts vatAccounts, Money amount, VatTag vat) =>
        new(vatAccounts.AccountFor(vat.Role), amount, vat);

    /// <summary>The line where the whole amount was paid from or received to, on the opposite side.</summary>
    private static VoucherLine CounterLine(SimpleEntry entry, EntryDirection direction) =>
        new(entry.CounterAccountNumber, -ForDirection(direction, entry.Amount));

    /// <summary>An amount as a debit for an expense and as a credit for income.</summary>
    private static Money ForDirection(EntryDirection direction, Money amount) =>
        direction == EntryDirection.Expense ? amount : -amount;

    private static VoucherDraft Draft(SimpleEntry entry, IEnumerable<VoucherLine> lines) =>
        new(entry.Date, entry.Description, lines);
}
