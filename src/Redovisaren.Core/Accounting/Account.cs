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
    /// <param name="line">The line of the bokslut that the account's amounts are shown on, or null while the owner has chosen none.</param>
    /// <exception cref="ArgumentException">
    /// The number or the name breaks a rule in <see cref="Check"/>, or the line is not for an account of the type
    /// (<see cref="StatementLayout.Fits"/>).
    /// </exception>
    public Account(string number, string name, AccountType type, bool isActive = true, StatementLine? line = null)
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

        if (line is { } chosen && !StatementLayout.Fits(chosen, type))
        {
            throw new ArgumentException($"An account of type {type} cannot be put on the line {chosen}.", nameof(line));
        }

        Number = number;
        Name = name.Trim();
        Type = type;
        IsActive = isActive;
        Line = line;
    }

    public string Number { get; }

    public string Name { get; }

    public AccountType Type { get; }

    /// <summary>An inactive account stays in old vouchers but cannot be used in new ones.</summary>
    public bool IsActive { get; init; }

    /// <summary>
    /// The line of a micro-enterprise's income statement or balance sheet that the account's amounts are shown on, or
    /// null while the owner has chosen none. The reports show such an account on its own, so that its amount is never
    /// left out without a word (CLAUDE.md rule 14).
    /// </summary>
    public StatementLine? Line { get; }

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
