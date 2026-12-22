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
    private readonly Func<AccountForm, Account?> _add;
    private readonly Action<string> _choose;

    /// <param name="kind">The type and the line of the bokslut that the account gets.</param>
    /// <param name="purpose">What the account is for, such as Kundfordringar (see <see cref="Purpose"/>).</param>
    /// <param name="add">
    /// Adds the account that a form describes to the chart and shows it in the lists of the page. Returns the account, or
    /// null after showing next to the form's fields what is wrong.
    /// </param>
    /// <param name="choose">Chooses an account in the list, by its number.</param>
    public NewAccountForList((AccountType Type, StatementLine Line) kind, string purpose, Func<AccountForm, Account?> add, Action<string> choose)
    {
        _kind = kind;
        Purpose = purpose;
        _add = add;
        _choose = choose;
        Placement = Texts.Format(Strings.NewAccountPlacement, Texts.TypeName(kind.Type), Texts.LineName(kind.Line));
        OpenCommand = new RelayCommand(() => IsOpen = true);
        AddCommand = new RelayCommand(Add);
        CancelCommand = new RelayCommand(Reset);
        Reset();
    }

    /// <summary>
    /// What the account is for, such as Kundfordringar: the name that the form starts with, and what a screen reader
    /// names the form's fields and buttons after, since the page can show two such forms.
    /// </summary>
    public string Purpose { get; }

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
    public bool HasInput => Form.TrimmedNumber.Length > 0 || Form.Name.Trim() != Purpose;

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
        Reset();
    }

    /// <summary>
    /// Hides the form and empties it for the next account: the fields and the errors, with the type, the line and the
    /// name that it starts with.
    /// </summary>
    private void Reset()
    {
        IsOpen = false;
        Form.Clear();
        Form.Type = _kind.Type;
        Form.Line = _kind.Line;
        Form.Name = Purpose;
    }
}
