using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A balance sheet account in the table, with its opening balance in the debit or the credit column.</summary>
public sealed class OpeningBalanceRow : DebitCreditRow
{
    /// <param name="balance">The balance saved in the file: a debit above zero, a credit below.</param>
    public OpeningBalanceRow(Account account, Money balance)
    {
        Number = account.Number;
        Name = account.Name;
        DebitName = Texts.Format(Strings.DebitField, account.Number, account.Name);
        CreditName = Texts.Format(Strings.CreditField, account.Number, account.Name);
        Show(balance);
    }

    public string Number { get; }

    public string Name { get; }

    /// <summary>What a screen reader calls the debit field, such as "Debet för 1910 Bankkonto".</summary>
    public string DebitName { get; }

    public string CreditName { get; }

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
                .Select(account => new OpeningBalanceRow(account, balances.GetValueOrDefault(account.Number))),
        ];
        foreach (var row in Rows)
        {
            // The sums follow what the user types.
            row.PropertyChanged += (_, _) => Sums.Update(Rows);
        }

        SaveCommand = new RelayCommand(Save);
        Sums.Update(Rows);
    }

    /// <summary>Where the balances come from, and the day they are for.</summary>
    public string Hint { get; }

    public IReadOnlyList<OpeningBalanceRow> Rows { get; }

    /// <summary>The sums of the columns. A page without balances can be saved, so they are always compared.</summary>
    public DebitCreditSums Sums { get; } = new(quietUntilTyped: false);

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

    private void Save()
    {
        Status = Problem = null;

        // Nothing in a locked year can change, so that is the reason to give, whatever else is wrong on the page.
        if (_year.IsLocked)
        {
            Problem = Strings.OpeningBalancesLocked;
            return;
        }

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
            row.Show(balances[row.Number]);
        }

        Status = Texts.SavedNow(Strings.OpeningBalancesSaved);
    }

    /// <summary>Reads the balance of every row, and shows next to each row that cannot be read what is wrong.</summary>
    /// <returns>The balance of each row, zero for an empty row, or null when a row cannot be read.</returns>
    private Dictionary<string, Money>? ReadBalances()
    {
        var balances = new Dictionary<string, Money>();
        foreach (var row in Rows)
        {
            row.TryReadAmount(out var balance);
            balances.Add(row.Number, balance);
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
