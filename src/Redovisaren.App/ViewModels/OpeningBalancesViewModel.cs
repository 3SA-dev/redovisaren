using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A balance sheet account in the table, with its opening balance in the debit or the credit column.</summary>
public sealed class OpeningBalanceRow : ObservableObject
{
    private readonly Action _changed;
    private string _debit;
    private string _credit;

    /// <param name="balance">The balance saved in the file: a debit above zero, a credit below.</param>
    /// <param name="changed">Called when the user changes the debit or the credit, so that the sums follow.</param>
    public OpeningBalanceRow(Account account, Money balance, Action changed)
    {
        Number = account.Number;
        Name = account.Name;
        DebitName = Texts.Format(Strings.DebitField, account.Number, account.Name);
        CreditName = Texts.Format(Strings.CreditField, account.Number, account.Name);
        (_debit, _credit) = DebitCredit.Write(balance);
        _changed = changed;
    }

    public string Number { get; }

    public string Name { get; }

    /// <summary>What a screen reader calls the debit field, such as "Debet för 1910 Bankkonto".</summary>
    public string DebitName { get; }

    public string CreditName { get; }

    public string Debit
    {
        get => _debit;
        set
        {
            if (SetProperty(ref _debit, value))
            {
                _changed();
            }
        }
    }

    public string Credit
    {
        get => _credit;
        set
        {
            if (SetProperty(ref _credit, value))
            {
                _changed();
            }
        }
    }

    public string? Error
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Shows a saved balance the way the program writes amounts, such as "1 234,56" for "1234.56".</summary>
    public void Show(Money balance) => (Debit, Credit) = DebitCredit.Write(balance);
}

/// <summary>
/// The opening balances (ingående balanser) of the first fiscal year in the file: the balance sheet
/// accounts at the start of the year, typed from the previous year's bokslut. While the user types,
/// the page adds up the two columns and says how much they differ.
/// </summary>
public sealed class OpeningBalancesViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private readonly FiscalYear _year;

    public OpeningBalancesViewModel(BookkeepingFile file)
    {
        _file = file;

        // Only the first year is typed by hand. A later year will start from the bokslut of the year before it.
        _year = file.FiscalYears()[0];
        Hint = Texts.Format(Strings.OpeningBalancesHint, DateText.Format(_year.Start));
        var balances = file.Ledger(_year).OpeningBalances;

        // An inactive account keeps its row while it has a balance, so that a save never drops a balance that is not shown.
        Rows =
        [
            .. file.Chart().Accounts
                .Where(account => account.IsBalanceSheetAccount && (account.IsActive || balances.ContainsKey(account.Number)))
                .Select(account => new OpeningBalanceRow(account, balances.GetValueOrDefault(account.Number), UpdateTotals)),
        ];
        SaveCommand = new RelayCommand(Save);
        UpdateTotals();
    }

    /// <summary>Where the balances come from, and the day they are for.</summary>
    public string Hint { get; }

    public IReadOnlyList<OpeningBalanceRow> Rows { get; }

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

    /// <summary>A sentence that says whether debit and credit are equal, or how much they differ.</summary>
    public string Difference
    {
        get;
        private set => SetProperty(ref field, value);
    } = "";

    /// <summary>What the last save did.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Says next to the save button that the balances were not saved, and why.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand SaveCommand { get; }

    private void UpdateTotals()
    {
        var debitsRead = TrySum(row => row.Debit, out var debit);
        var creditsRead = TrySum(row => row.Credit, out var credit);
        DebitTotal = debit.ToString();
        CreditTotal = credit.ToString();
        Difference = !debitsRead || !creditsRead ? Strings.DifferenceUnknown
            : debit == credit ? Strings.DebitEqualsCredit
            : debit > credit ? Texts.Format(Strings.DebitExceedsCredit, debit - credit)
            : Texts.Format(Strings.CreditExceedsDebit, credit - debit);
    }

    /// <summary>Adds up one column as typed, leaving out the fields that are not amounts.</summary>
    /// <returns>Whether every field in the column is empty or an amount.</returns>
    private bool TrySum(Func<OpeningBalanceRow, string> column, out Money sum)
    {
        sum = Money.Zero;
        var allRead = true;
        foreach (var row in Rows)
        {
            if (DebitCredit.TryReadColumn(column(row), out var amount))
            {
                sum += amount;
            }
            else
            {
                allRead = false;
            }
        }

        return allRead;
    }

    private void Save()
    {
        Status = Problem = null;
        if (ReadBalances() is not { } balances)
        {
            Problem = Strings.OpeningBalancesNotSaved;
            return;
        }

        var errors = _file.SetOpeningBalances(_year, balances);
        if (errors.Count > 0)
        {
            ShowErrors(errors);
            return;
        }

        foreach (var row in Rows)
        {
            row.Show(balances.GetValueOrDefault(row.Number));
        }

        Status = Texts.SavedNow(Strings.OpeningBalancesSaved);
    }

    /// <summary>Reads the balance of every row, and shows next to each row that cannot be read what is wrong.</summary>
    /// <returns>The balances that are not zero, or null when a row cannot be read.</returns>
    private Dictionary<string, Money>? ReadBalances()
    {
        var balances = new Dictionary<string, Money>();
        foreach (var row in Rows)
        {
            var error = DebitCredit.Read(row.Debit, row.Credit, out var balance);
            row.Error = error is { } kind ? Texts.DebitCreditError(kind) : null;
            if (!balance.IsZero)
            {
                balances.Add(row.Number, balance);
            }
        }

        return Rows.All(row => row.Error is null) ? balances : null;
    }

    /// <summary>Shows each error from the file next to the row it is about, and the others next to the save button.</summary>
    private void ShowErrors(IReadOnlyList<OpeningBalanceError> errors)
    {
        foreach (var row in Rows)
        {
            row.Error = errors.Where(e => e.AccountNumber == row.Number).Select(e => Texts.OpeningBalanceError(e.Kind)).FirstOrDefault();
        }

        // A row with an error can be far above the button, so then the sentence next to the button says where to look.
        Problem = Rows.Any(row => row.Error is not null) ? Strings.OpeningBalancesNotSaved : Texts.OpeningBalanceError(errors[0].Kind);
    }
}
