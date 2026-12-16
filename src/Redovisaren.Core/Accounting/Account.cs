namespace Redovisaren.Core.Accounting;

public enum AccountType
{
    /// <summary>Tillgång (asset).</summary>
    Asset,

    /// <summary>Skuld (liability).</summary>
    Liability,

    /// <summary>Eget kapital (equity).</summary>
    Equity,

    /// <summary>Intäkt (revenue).</summary>
    Revenue,

    /// <summary>Kostnad (expense).</summary>
    Expense,
}

/// <summary>Why an account cannot be added or changed. The user interface turns these into Swedish text.</summary>
public enum AccountErrorKind
{
    MissingNumber,

    /// <summary>The number has something other than the digits 0–9.</summary>
    NumberNotDigits,

    /// <summary>Another account in the chart already has the number.</summary>
    NumberInUse,

    MissingName,
}

/// <summary>An account in the chart of accounts, identified by its number.</summary>
public sealed record Account
{
    /// <exception cref="ArgumentException">The number or the name breaks a rule in <see cref="Check"/>.</exception>
    public Account(string number, string name, AccountType type, bool isActive = true)
    {
        if (Check(number, name) is [var error, ..])
        {
            throw new ArgumentException(
                $"The account cannot be made: {error}.",
                error == AccountErrorKind.MissingName ? nameof(name) : nameof(number));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        Number = number;
        Name = name.Trim();
        Type = type;
        IsActive = isActive;
    }

    public string Number { get; }

    public string Name { get; }

    public AccountType Type { get; }

    /// <summary>An inactive account stays in old vouchers but cannot be used in new ones.</summary>
    public bool IsActive { get; init; }

    /// <summary>True for accounts that belong in the balance sheet rather than the income statement.</summary>
    public bool IsBalanceSheetAccount => Type is AccountType.Asset or AccountType.Liability or AccountType.Equity;

    /// <summary>
    /// What is wrong with a number and a name for an account, without looking at other accounts.
    /// The number is used as it is, so surrounding spaces count as wrong.
    /// </summary>
    public static IReadOnlyList<AccountErrorKind> Check(string? number, string? name)
    {
        var errors = new List<AccountErrorKind>();
        if (string.IsNullOrEmpty(number))
        {
            errors.Add(AccountErrorKind.MissingNumber);
        }
        else if (!number.All(char.IsAsciiDigit))
        {
            errors.Add(AccountErrorKind.NumberNotDigits);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(AccountErrorKind.MissingName);
        }

        return errors;
    }
}
