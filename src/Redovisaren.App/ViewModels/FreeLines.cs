using System.Collections.ObjectModel;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>A line on the Fri tab as the owner types it: an account, and an amount in the debit or the credit column.</summary>
public sealed class FreeLineRow : ObservableObject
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

    public string Debit
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string Credit
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? Error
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
    private DebitCreditTotals _totals = new(Money.Zero, Money.Zero, AllRead: true);

    /// <summary>The rows that the last lines were made from, in the order of the lines, so that an error about a line is shown next to its row.</summary>
    private List<FreeLineRow> _builtRows = [];

    /// <param name="accounts">The accounts that the rows can use.</param>
    public FreeLines(IReadOnlyList<AccountChoice> accounts)
    {
        Accounts = accounts;

        // The sums follow the rows that are added and removed, and what is typed on them.
        Rows.CollectionChanged += (_, _) => UpdateTotals();
        AddRowCommand = new RelayCommand(AddRow);
        AddEmptyRows();
    }

    public IReadOnlyList<AccountChoice> Accounts { get; }

    public ObservableCollection<FreeLineRow> Rows { get; } = [];

    /// <summary>The sum of the debit column as typed, without the fields that are not amounts.</summary>
    public string DebitTotal
    {
        get;
        private set => SetProperty(ref field, value);
    } = "";

    /// <summary>The sum of the credit column as typed, without the fields that are not amounts.</summary>
    public string CreditTotal
    {
        get;
        private set => SetProperty(ref field, value);
    } = "";

    /// <summary>A sentence that says whether debit and credit are equal, or how much they differ. Null while nothing is typed.</summary>
    public string? Difference
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Whether every amount can be read and the two columns add up to the same, above zero.</summary>
    public bool IsBalanced => _totals is { AllRead: true, Difference.IsZero: true, Debit.IsPositive: true };

    public ICommand AddRowCommand { get; }

    /// <summary>The typed lines, or null after saying next to each row what is wrong. Empty rows are left out.</summary>
    public IReadOnlyList<VoucherLine>? TryBuildLines()
    {
        foreach (var row in Rows)
        {
            row.Error = null;
        }

        _builtRows = [.. Rows.Where(row => !row.IsEmpty)];
        var lines = new List<VoucherLine>();
        foreach (var row in _builtRows)
        {
            if (DebitCredit.Read(row.Debit, row.Credit, out var amount) is { } error)
            {
                row.Error = Texts.DebitCreditError(error);
            }
            else if (row.AccountNumber is not { } account)
            {
                row.Error = Strings.ChooseAccount;
            }
            else
            {
                lines.Add(new VoucherLine(account, amount));
            }
        }

        return lines.Count == _builtRows.Count ? lines : null;
    }

    /// <summary>Shows next to each row the errors about its line.</summary>
    /// <param name="errors">Why the voucher made of the last lines was not booked.</param>
    /// <param name="year">The fiscal year the voucher was booked in.</param>
    /// <returns>The errors that are not about one line, which the form shows elsewhere.</returns>
    public IReadOnlyList<VoucherError> ShowErrors(IReadOnlyList<VoucherError> errors, FiscalYear year)
    {
        for (var i = 0; i < _builtRows.Count; i++)
        {
            var line = i;
            _builtRows[i].Error = errors.Where(e => e.LineIndex == line).Select(e => Texts.VoucherError(e, year)).FirstOrDefault();
        }

        return [.. errors.Where(e => e.LineIndex is null)];
    }

    /// <summary>Empties the tab for the next voucher.</summary>
    public void Clear()
    {
        Rows.Clear();
        AddEmptyRows();
    }

    /// <summary>A voucher has at least two lines, so the tab starts with two empty rows.</summary>
    private void AddEmptyRows()
    {
        AddRow();
        AddRow();
    }

    private void AddRow()
    {
        var row = new FreeLineRow(this);
        row.PropertyChanged += (_, _) => UpdateTotals();
        Rows.Add(row);
    }

    private void UpdateTotals()
    {
        _totals = DebitCredit.Totals(Rows.Select(row => (row.Debit, row.Credit)));
        DebitTotal = _totals.Debit.ToString();
        CreditTotal = _totals.Credit.ToString();

        // Before anything is typed there is nothing to compare.
        var anythingTyped = Rows.Any(row => !string.IsNullOrWhiteSpace(row.Debit) || !string.IsNullOrWhiteSpace(row.Credit));
        Difference = anythingTyped ? Texts.Difference(_totals) : null;
    }
}
