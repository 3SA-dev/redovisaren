using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>The fields of one account as the user types them, with the errors shown next to them.</summary>
public sealed class AccountForm : ObservableObject
{
    public static IReadOnlyList<Choice<AccountType>> TypeChoices { get; } =
        [.. Enum.GetValues<AccountType>().Select(type => new Choice<AccountType>(type, Texts.TypeName(type)))];

    private static readonly Dictionary<AccountType, IReadOnlyList<Choice<StatementLine>>> LineChoicesByType =
        Enum.GetValues<AccountType>().ToDictionary(
            type => type,
            type => (IReadOnlyList<Choice<StatementLine>>)[.. StatementLayout.LinesFor(type).Select(line => new Choice<StatementLine>(line, Texts.LineName(line)))]);

    public string Number
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    /// <summary>The type. Another type takes away a line that its list does not offer.</summary>
    public AccountType? Type
    {
        get;
        set
        {
            if (!SetProperty(ref field, value))
            {
                return;
            }

            if (!LineChoices.Any(choice => choice.Value == Line))
            {
                Line = null;
            }

            OnPropertyChanged(nameof(LineChoices));
            OnPropertyChanged(nameof(CanChooseLine));
        }
    }

    /// <summary>The line of the bokslut that the account is shown on, or null until one is chosen.</summary>
    public StatementLine? Line
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>The lines that an account of the chosen type can be put on, in the order of the bokslut.</summary>
    public IReadOnlyList<Choice<StatementLine>> LineChoices => Type is { } type ? LineChoicesByType[type] : [];

    /// <summary>Whether a line can be chosen, which needs a type first.</summary>
    public bool CanChooseLine => Type is not null;

    public bool IsActive
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    /// <summary>False for an account that something is booked on: its number and type stay as they are.</summary>
    public bool CanChangeNumberAndType { get; init; } = true;

    /// <summary>The number as typed, without spaces around it.</summary>
    public string TrimmedNumber => Number.Trim();

    /// <summary>
    /// Whether a number, a name or a type is typed or chosen, as in a new account that is not added yet. A line needs a
    /// type first.
    /// </summary>
    public bool HasInput => !string.IsNullOrWhiteSpace(Number) || !string.IsNullOrWhiteSpace(Name) || Type is not null;

    public string? NumberError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string? NameError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string? TypeError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The fields of an account that exists.</summary>
    public static AccountForm For(Account account, bool canChangeNumberAndType) => new()
    {
        Number = account.Number,
        Name = account.Name,
        Type = account.Type,
        Line = account.Line,
        IsActive = account.IsActive,
        CanChangeNumberAndType = canChangeNumberAndType,
    };

    /// <summary>
    /// Whether the fields describe another account than the one given, as when its changes are not saved. The spaces
    /// around the number and the name do not count, since the account is saved without them.
    /// </summary>
    public bool Differs(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return (TrimmedNumber, Name.Trim(), Type, Line, IsActive) != (account.Number, account.Name, account.Type, account.Line, account.IsActive);
    }

    /// <summary>
    /// The account that the fields describe, checked against the chart. Null after showing what is
    /// wrong next to the fields.
    /// </summary>
    /// <param name="replacing">The account that is being changed, which may keep its number; null for a new account.</param>
    public Account? TryBuild(ChartOfAccounts chart, string? replacing = null)
    {
        ArgumentNullException.ThrowIfNull(chart);
        var number = TrimmedNumber;
        var errors = chart.CheckAccount(number, Name, replacing);
        NumberError = errors.Where(e => e != AccountErrorKind.MissingName).Select(e => Texts.AccountError(e, number)).FirstOrDefault();
        NameError = errors.Contains(AccountErrorKind.MissingName) ? Texts.AccountError(AccountErrorKind.MissingName, number) : null;
        TypeError = Type is null ? Strings.AccountMissingType : null;
        return errors.Count == 0 && Type is { } type ? new Account(number, Name, type, IsActive, Line) : null;
    }

    /// <summary>
    /// Adds the account that the fields describe to the chart in the file, checked against the chart as the file has it
    /// now. Null after showing what is wrong next to the fields, and then nothing is added.
    /// </summary>
    public Account? TryAddTo(BookkeepingFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (TryBuild(file.Chart()) is not { } account)
        {
            return null;
        }

        file.AddAccount(account);
        return account;
    }

    /// <summary>Empties the fields for the next new account. The line goes with the type.</summary>
    public void Clear()
    {
        Number = "";
        Name = "";
        Type = null;
        NumberError = NameError = TypeError = null;
    }
}
