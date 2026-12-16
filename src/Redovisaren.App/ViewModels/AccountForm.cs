using Redovisaren.App.Resources;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>An account type and its Swedish name, for a list to choose from.</summary>
public sealed record AccountTypeChoice(AccountType Type, string Name);

/// <summary>The fields of one account as the user types them, with the errors shown next to them.</summary>
public sealed class AccountForm : ObservableObject
{
    public static IReadOnlyList<AccountTypeChoice> TypeChoices { get; } =
        [.. Enum.GetValues<AccountType>().Select(type => new AccountTypeChoice(type, Texts.TypeName(type)))];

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

    public AccountType? Type
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool IsActive
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    /// <summary>False for an account that something is booked on: its number and type stay as they are.</summary>
    public bool CanChangeNumberAndType { get; init; } = true;

    /// <summary>The number as typed, without spaces around it.</summary>
    public string TrimmedNumber => Number.Trim();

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
        IsActive = account.IsActive,
        CanChangeNumberAndType = canChangeNumberAndType,
    };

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
        return errors.Count == 0 && Type is { } type ? new Account(number, Name, type, IsActive) : null;
    }

    /// <summary>Empties the fields for the next new account.</summary>
    public void Clear()
    {
        Number = "";
        Name = "";
        Type = null;
        NumberError = NameError = TypeError = null;
    }
}
