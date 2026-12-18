using Redovisaren.Core.Accounting;

namespace Redovisaren.Core.Reports;

/// <summary>A line of an account in the huvudbok.</summary>
/// <param name="Voucher">The voucher that the line is on.</param>
/// <param name="Line">The line itself.</param>
/// <param name="Balance">The account's balance after the line.</param>
public sealed record LedgerEntry(Voucher Voucher, VoucherLine Line, Money Balance);

/// <summary>An account in the huvudbok of a period: its balance at the start, its lines and its balance at the end.</summary>
public sealed class LedgerAccount
{
    /// <param name="number">The account number.</param>
    /// <param name="openingBalance">The balance at the start of the period.</param>
    /// <param name="lines">The account's lines in the period, in the order of the dagbok.</param>
    internal LedgerAccount(string number, Money openingBalance, IEnumerable<(Voucher Voucher, VoucherLine Line)> lines)
    {
        Number = number;
        OpeningBalance = openingBalance;
        var entries = new List<LedgerEntry>();
        var balance = openingBalance;
        foreach (var (voucher, line) in lines)
        {
            balance += line.Amount;
            entries.Add(new LedgerEntry(voucher, line, balance));
        }

        Entries = entries;
        ClosingBalance = balance;
        Sums = DebitCredit.Sum(entries.Select(e => e.Line.Amount));
    }

    public string Number { get; }

    /// <summary>
    /// The balance at the start of the period: the opening balance of the fiscal year plus the vouchers dated before
    /// the period. A debit balance is above zero, a credit balance below.
    /// </summary>
    public Money OpeningBalance { get; }

    /// <summary>The account's lines in the period, by date and then by voucher number, each with the balance after it.</summary>
    public IReadOnlyList<LedgerEntry> Entries { get; }

    /// <summary>The debits and the credits of the period.</summary>
    public (Money Debit, Money Credit) Sums { get; }

    /// <summary>The balance at the end of the period.</summary>
    public Money ClosingBalance { get; }
}

/// <summary>
/// The huvudbok of a period: the vouchers of the dagbok, account by account, so that the books can be read
/// systematically (docs/regler.md, Bokföring). It has every account with a balance at the start of the period or
/// lines in it, ordered by account number.
/// </summary>
public sealed class GeneralLedger
{
    /// <exception cref="ArgumentException">The period is not within the fiscal year of the books.</exception>
    public GeneralLedger(IReadOnlyLedger ledger, ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(period);
        var journal = new Journal(ledger, period);
        var openingBalances = ledger.BalancesBefore(period.Start);
        var lines = journal.Vouchers
            .SelectMany(voucher => voucher.Lines, (voucher, line) => (Voucher: voucher, Line: line))
            .ToLookup(entry => entry.Line.AccountNumber);

        Period = period;
        Accounts =
        [
            .. openingBalances.Keys.Union(lines.Select(account => account.Key))
                .Order(StringComparer.Ordinal)
                .Select(number => new LedgerAccount(number, openingBalances.GetValueOrDefault(number), lines[number]))
                .Where(account => !account.OpeningBalance.IsZero || account.Entries.Count > 0),
        ];
    }

    public ReportPeriod Period { get; }

    public IReadOnlyList<LedgerAccount> Accounts { get; }
}
