using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>
/// The dagbok of a period: its vouchers in the order of their dates, and on the same day in the order of their
/// numbers, so that the books can be read in time order (docs/regler.md, Bokföring).
/// </summary>
public sealed class Journal
{
    /// <exception cref="ArgumentException">The period is not within the fiscal year of the books.</exception>
    public Journal(IReadOnlyLedger ledger, ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(period);
        if (!period.IsWithin(ledger.FiscalYear))
        {
            throw new ArgumentException("The period is not within the fiscal year of the books.", nameof(period));
        }

        Vouchers = [.. ledger.Vouchers.Where(v => period.Contains(v.Date)).OrderBy(v => v.Date).ThenBy(v => v.Number)];
        Lines = [.. Vouchers.SelectMany(voucher => voucher.Lines, (voucher, line) => (Voucher: voucher, Line: line))];
        Sums = DebitCredit.Sum(Lines.Select(entry => entry.Line.Amount));
    }

    /// <summary>The vouchers dated in the period, by date and then by number.</summary>
    public IReadOnlyList<Voucher> Vouchers { get; }

    /// <summary>The lines of the vouchers, each with its voucher, in the order of the vouchers.</summary>
    public IReadOnlyList<(Voucher Voucher, VoucherLine Line)> Lines { get; }

    /// <summary>The debits and the credits of all the vouchers. They are equal, since every voucher balances.</summary>
    public (Money Debit, Money Credit) Sums { get; }
}
