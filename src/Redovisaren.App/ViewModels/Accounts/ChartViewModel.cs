using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>One account in the list, with its type, its line of the bokslut and its state in Swedish.</summary>
public sealed class AccountRow(Account account)
{
    public Account Account { get; } = account;

    public string Number => Account.Number;

    public string Name => Account.Name;

    public string TypeName => Texts.TypeName(Account.Type);

    public string LineName => Account.Line is { } line ? Texts.LineName(line) : Strings.NoStatementLine;

    public string State => Account.IsActive ? Strings.AccountActive : Strings.AccountInactive;
}

/// <summary>
/// The chart of accounts: the list of accounts, and next to it a panel with the form for a new account or, when an
/// account is chosen in the list, the form that changes it.
/// </summary>
public sealed class ChartViewModel : ObservableObject, IListWithPanel, IFormPage
{
    private readonly BookkeepingFile _file;

    public ChartViewModel(BookkeepingFile file)
    {
        _file = file;
        NewCommand = new RelayCommand(ShowNewAccount);
        AddCommand = new RelayCommand(Add);
        SaveCommand = new RelayCommand(Save, () => ChosenAccount is not null);
        RemoveCommand = new RelayCommand(Remove, () => ChosenAccount is { CanChangeNumberAndType: true });
        Reload(selectedNumber: null);
    }

    /// <inheritdoc/>
    public event EventHandler? PanelShown;

    /// <inheritdoc/>
    public event EventHandler<object>? RowAdded;

    public IReadOnlyList<AccountRow> Accounts
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>The account chosen in the list, or null while the panel shows the form for a new account.</summary>
    public AccountRow? Selected
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ChosenAccount = value is null ? null : AccountForm.For(value.Account, canChangeNumberAndType: !_file.IsAccountUsed(value.Number));
                EditProblem = null;
            }
        }
    }

    public AccountForm NewAccount { get; } = new();

    /// <summary>The fields of the chosen account, or null when no account is chosen.</summary>
    public AccountForm? ChosenAccount
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(ShowsNewAccount));
                OnPropertyChanged(nameof(SelectionHint));
            }
        }
    }

    /// <summary>Whether an account is chosen, so that the panel shows it.</summary>
    public bool HasSelection => ChosenAccount is not null;

    /// <summary>Whether no account is chosen, so that the panel shows the form for a new account.</summary>
    public bool ShowsNewAccount => ChosenAccount is null;

    /// <summary>What can be changed in the chosen account, or null while none is chosen.</summary>
    public string? SelectionHint => ChosenAccount switch
    {
        null => null,
        { CanChangeNumberAndType: true } => Strings.UnusedAccountHint,
        _ => Strings.UsedAccountHint,
    };

    /// <summary>Why the chosen account could not be changed or removed.</summary>
    public string? EditProblem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>What the last change did.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand NewCommand { get; }

    public ICommand AddCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand RemoveCommand { get; }

    /// <summary>Whether the form for a new account has something in it, or the chosen account is changed.</summary>
    public bool HasUnsavedChanges =>
        NewAccount.HasInput || (Selected is { } row && ChosenAccount is { } form && form.Differs(row.Account));

    private void Add()
    {
        Status = null;
        if (NewAccount.TryBuild(_file.Chart()) is not { } account)
        {
            return;
        }

        _file.AddAccount(account);
        NewAccount.Clear();
        Reload(selectedNumber: null);
        Status = Texts.SavedNow(Strings.AccountAdded, Texts.Account(account));
        RowAdded?.Invoke(this, Accounts.Single(row => row.Number == account.Number));
        ShowNewAccount();
    }

    private void Save()
    {
        Status = EditProblem = null;
        var number = Selected!.Number;
        if (ChosenAccount!.TryBuild(_file.Chart(), replacing: number) is not { } account)
        {
            return;
        }

        if (RefusedBySettings(_file.UpdateAccount(number, account), number))
        {
            return;
        }

        Reload(account.Number);
        Status = Texts.SavedNow(Strings.AccountSaved, Texts.Account(account));
    }

    private void Remove()
    {
        Status = EditProblem = null;
        var account = Selected!.Account;
        if (RefusedBySettings(_file.RemoveAccount(account.Number), account.Number))
        {
            return;
        }

        Reload(selectedNumber: null);
        Status = Texts.SavedNow(Strings.AccountRemoved, Texts.Account(account));
        ShowNewAccount();
    }

    /// <summary>Shows the form for a new account in the panel, and lets the page put the cursor in it.</summary>
    private void ShowNewAccount()
    {
        Selected = null;
        PanelShown?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Shows why the settings refused a change to an account, if they did.</summary>
    /// <param name="errors">What the change would break in the settings.</param>
    /// <param name="number">The account's number before the change.</param>
    /// <returns>Whether the settings refused the change.</returns>
    private bool RefusedBySettings(IReadOnlyList<SettingsError> errors, string number)
    {
        if (errors.Count > 0)
        {
            var neededFor = errors[0].Kind switch
            {
                SettingsErrorKind.VatCodeDoesNotFitAccount => Strings.AccountTypeNeededByTemplate,
                SettingsErrorKind.NotARevenueAccount or SettingsErrorKind.NotAnAssetAccount => Strings.AccountTypeNeededForInvoices,
                _ => Strings.AccountNeededBySettings,
            };
            EditProblem = Texts.Format(neededFor, number);
        }

        return errors.Count > 0;
    }

    /// <summary>Reads the accounts from the file again, and chooses the one with a number, if any.</summary>
    private void Reload(string? selectedNumber)
    {
        Accounts = [.. _file.Chart().Accounts.Select(a => new AccountRow(a))];
        Selected = Accounts.FirstOrDefault(a => a.Number == selectedNumber);
    }
}
