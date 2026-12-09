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

/// <summary>An account in the chart of accounts, identified by its number.</summary>
public sealed record Account
{
    public Account(string number, string name, AccountType type, bool isActive = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!number.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("An account number may contain digits only.", nameof(number));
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
}
