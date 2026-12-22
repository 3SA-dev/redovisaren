using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The form under a list of accounts for an account that the list lacks, such as the receivables of the invoicing. The
/// account is added to the chart at once and chosen in the list, so that the owner need not leave the page to add it
/// under Kontoplan, which would lose what is typed on the page. It gets the type that the list takes and the line of
/// the bokslut that such an account has, which the owner can change under Kontoplan. The owner types its number and
/// may change its name.
/// </summary>
public sealed class NewAccountForList : ObservableObject
{
    private readonly (AccountType Type, StatementLine Line) _kind;
    private readonly string _name;
    private readonly Func<AccountForm, Account?> _add;
    private readonly Action<string> _choose;

    /// <param name="kind">The type and the line of the bokslut that the account gets.</param>
    /// <param name="name">The name that the form starts with.</param>
    /// <param name="add">
    /// Adds the account that a form describes to the chart and shows it in the lists of the page. Returns the account, or
    /// null after showing next to the form's fields what is wrong.
    /// </param>
    /// <param name="choose">Chooses an account in the list, by its number.</param>
    public NewAccountForList((AccountType Type, StatementLine Line) kind, string name, Func<AccountForm, Account?> add, Action<string> choose)
    {
        _kind = kind;
        _name = name;
        _add = add;
        _choose = choose;
        Placement = Texts.Format(Strings.NewAccountPlacement, Texts.TypeName(kind.Type), Texts.LineName(kind.Line));
        OpenCommand = new RelayCommand(() => IsOpen = true);
        AddCommand = new RelayCommand(Add);
        CancelCommand = new RelayCommand(Close);
        Reset();
    }

    /// <summary>Whether the form shows: from Nytt konto until the account is added or the owner cancels.</summary>
    public bool IsOpen
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The number and the name as the owner types them, with the errors next to them.</summary>
    public AccountForm Form { get; } = new();

    /// <summary>The type and the line of the bokslut that the account gets, in a sentence over the fields.</summary>
    public string Placement { get; }

    /// <summary>Which account was added last, and when.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Whether a number or another name is typed in the form, which is lost unless the account is added.</summary>
    public bool HasInput => Form.TrimmedNumber.Length > 0 || Form.Name.Trim() != _name;

    public ICommand OpenCommand { get; }

    public ICommand AddCommand { get; }

    public ICommand CancelCommand { get; }

    private void Add()
    {
        if (_add(Form) is not { } account)
        {
            return;
        }

        _choose(account.Number);
        Status = Texts.SavedNow(Strings.AccountAddedToChart, Texts.Account(account));
        Close();
    }

    /// <summary>Hides the form, emptied for the next account.</summary>
    private void Close()
    {
        IsOpen = false;
        Reset();
    }

    /// <summary>Empties the fields and the errors, and gives the form the type, the line and the name that it starts with.</summary>
    private void Reset()
    {
        Form.Clear();
        Form.Type = _kind.Type;
        Form.Line = _kind.Line;
        Form.Name = _name;
    }
}
