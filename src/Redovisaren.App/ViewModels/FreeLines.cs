using System.Collections.ObjectModel;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>A line on the Fri tab as the owner types it: an account, and an amount in the debit or the credit column.</summary>
public sealed class FreeLineRow : DebitCreditRow
{
    public FreeLineRow(FreeLines lines)
    {
        Accounts = lines.Accounts;
        RemoveCommand = new RelayCommand(() => lines.Rows.Remove(this));
    }

    public IReadOnlyList<AccountChoice> Accounts { get; }

    /// <summary>The account, or null until the owner chooses one.</summary>
    public string? AccountNumber
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ICommand RemoveCommand { get; }

    /// <summary>Whether nothing is chosen or typed on the row, so that it is left out of the voucher.</summary>
    public bool IsEmpty => AccountNumber is null && string.IsNullOrWhiteSpace(Debit) && string.IsNullOrWhiteSpace(Credit);
}

/// <summary>
/// The Fri tab: lines that the owner types, such as a transfer from the private account to the company's bank
/// account. The tab adds up the two columns while the owner types, and the voucher can be booked once they are equal.
/// </summary>
public sealed class FreeLines : ObservableObject
{
    /// <param name="accounts">The accounts that the rows can use.</param>
    public FreeLines(IReadOnlyList<AccountChoice> accounts)
    {
        Accounts = accounts;

        // The sums follow the rows that are added and removed, and what is typed on them.
        Rows.CollectionChanged += (_, _) => Sums.Update(Rows);
        AddRowCommand = new RelayCommand(AddRow);
        AddEmptyRows();
    }

    public IReadOnlyList<AccountChoice> Accounts { get; }

    public ObservableCollection<FreeLineRow> Rows { get; } = [];

    /// <summary>The sums of the columns. A new voucher starts empty, so they are compared once an amount is typed.</summary>
    public DebitCreditSums Sums { get; } = new(quietUntilTyped: true);

    /// <summary>Whether every amount can be read and the two columns add up to the same, above zero.</summary>
    public bool IsBalanced => Sums.Totals is { AllRead: true, Difference.IsZero: true, Debit.IsPositive: true };

    public ICommand AddRowCommand { get; }

    /// <summary>Whether nothing is chosen or typed on any row.</summary>
    public bool IsEmpty => Rows.All(row => row.IsEmpty);

    /// <summary>The typed lines, or null after saying next to each row what is wrong. Empty rows are left out.</summary>
    public IReadOnlyList<VoucherLine>? TryBuildLines()
    {
        foreach (var row in Rows)
        {
            row.Error = null;
        }

        var filled = FilledRows();
        var lines = new List<VoucherLine>();
        foreach (var row in filled)
        {
            if (!row.TryReadAmount(out var amount))
            {
                continue;
            }

            if (row.AccountNumber is not { } account)
            {
                row.Error = Strings.ChooseAccount;
            }
            else
            {
                lines.Add(new VoucherLine(account, amount));
            }
        }

        return lines.Count == filled.Count ? lines : null;
    }

    /// <summary>Shows next to each row the errors about its line, right after the lines were made and booking refused them.</summary>
    /// <param name="errors">Why the voucher made of the lines was not booked.</param>
    /// <param name="year">The fiscal year the voucher was booked in.</param>
    /// <returns>The errors that are not about one line, which the form shows elsewhere.</returns>
    public IReadOnlyList<VoucherError> ShowErrors(IReadOnlyList<VoucherError> errors, FiscalYear year)
    {
        // The lines were made from the filled rows, in the same order.
        foreach (var (line, row) in FilledRows().Index())
        {
            row.Error = errors.Where(e => e.LineIndex == line).Select(e => Texts.VoucherError(e, year)).FirstOrDefault();
        }

        return [.. errors.Where(e => e.LineIndex is null)];
    }

    /// <summary>Empties the tab for the next voucher.</summary>
    public void Clear()
    {
        Rows.Clear();
        AddEmptyRows();
    }

    /// <summary>The rows that something is chosen or typed on. The empty rows are left out of the voucher.</summary>
    private List<FreeLineRow> FilledRows() => [.. Rows.Where(row => !row.IsEmpty)];

    /// <summary>A voucher has at least two lines, so the tab starts with two empty rows.</summary>
    private void AddEmptyRows()
    {
        AddRow();
        AddRow();
    }

    private void AddRow()
    {
        var row = new FreeLineRow(this);
        row.PropertyChanged += (_, _) => Sums.Update(Rows);
        Rows.Add(row);
    }
}
