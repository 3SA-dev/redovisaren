using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>A voucher line as the program shows it: the account, and the amount in the debit or the credit column.</summary>
public sealed record LineRow(string Account, string Debit, string Credit)
{
    /// <summary>Voucher lines, each with the name of its account from the chart.</summary>
    public static IReadOnlyList<LineRow> For(IEnumerable<VoucherLine> lines, ChartOfAccounts chart) =>
        [.. lines.Select(line => For(line, chart))];

    private static LineRow For(VoucherLine line, ChartOfAccounts chart)
    {
        var (debit, credit) = DebitCredit.Write(line.Amount);
        return new LineRow(Texts.Account(chart, line.AccountNumber), debit, credit);
    }
}
