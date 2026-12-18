using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A row of the huvudbok: the balance of an account at the start, a line of a voucher, the sums or the balance at the end.</summary>
/// <param name="Account">The account, as in "1910 Bankkonto". The page shows it as a heading above the account's rows.</param>
/// <param name="VoucherNumber">The voucher of the line, or null for the other rows.</param>
/// <param name="Date">The voucher's date, or null.</param>
/// <param name="Description">The voucher's description, or what the row is, such as "Ingående saldo".</param>
/// <param name="Debit">The amount of the line or the sum of the debits, or empty.</param>
/// <param name="Credit">The amount of the line or the sum of the credits, or empty.</param>
/// <param name="Balance">The balance after the line, at the start or at the end, or empty.</param>
/// <param name="IsTotal">Whether the row is the sums or the balance at the end, which are in bold.</param>
public sealed record LedgerRow(
    string Account,
    int? VoucherNumber,
    string? Date,
    string Description,
    string Debit,
    string Credit,
    string Balance,
    bool IsTotal = false)
    : ReportRow(VoucherNumber)
{
    /// <summary>The rows of an account: the balance at the start, each line, the sums and the balance at the end.</summary>
    /// <param name="account">The account in the huvudbok.</param>
    /// <param name="name">The account as the program shows it.</param>
    public static IEnumerable<LedgerRow> For(LedgerAccount account, string name) =>
    [
        new(name, VoucherNumber: null, Date: null, Strings.OpeningBalanceRow, "", "", account.OpeningBalance.ToString()),
        .. account.Entries.Select(entry => Entry(name, entry)),
        new(name, VoucherNumber: null, Date: null, Strings.TotalRow, account.Sums.Debit.ToString(), account.Sums.Credit.ToString(), "", IsTotal: true),
        new(name, VoucherNumber: null, Date: null, Strings.ClosingBalanceRow, "", "", account.ClosingBalance.ToString(), IsTotal: true),
    ];

    private static LedgerRow Entry(string name, LedgerEntry entry)
    {
        var voucher = entry.Voucher;
        var (debit, credit) = DebitCredit.Write(entry.Line.Amount);
        return new LedgerRow(name, voucher.Number, DateText.Format(voucher.Date), voucher.Description, debit, credit, entry.Balance.ToString());
    }
}

/// <summary>
/// The huvudbok: the vouchers of the chosen days account by account, each account with its balance at the start, every
/// line with the balance after it, the sums and the balance at the end. The bank account's rows can be compared with a
/// bank statement, and the account of the debt to the owner shows how much the company owes.
/// </summary>
public sealed class GeneralLedgerViewModel(BookkeepingFile file, ReportPeriodForm period, Action<int> showVoucher)
    : ReportViewModel(file, period, showVoucher, Strings.NoAccountsInPeriod)
{
    protected override IReadOnlyList<ReportRow> ReadRows()
    {
        var chart = File.Chart();
        var ledger = new GeneralLedger(File.Ledger(Period.Year), Period.Period);
        return [.. ledger.Accounts.SelectMany(account => LedgerRow.For(account, Texts.Account(chart, account.Number)))];
    }
}
