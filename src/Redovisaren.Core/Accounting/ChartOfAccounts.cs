namespace Redovisaren.Core.Accounting;

/// <summary>
/// The accounts a company uses. Which accounts exist is the owner's choice: nothing in the
/// program assumes a particular account number.
/// </summary>
public sealed class ChartOfAccounts
{
    private readonly SortedDictionary<string, Account> _accounts = new(StringComparer.Ordinal);

    /// <exception cref="ArgumentException">Two accounts have the same number.</exception>
    public ChartOfAccounts(IEnumerable<Account> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        foreach (var account in accounts)
        {
            if (!_accounts.TryAdd(account.Number, account))
            {
                throw new ArgumentException($"Account number {account.Number} appears twice.", nameof(accounts));
            }
        }
    }

    /// <summary>All accounts, ordered by account number.</summary>
    public IEnumerable<Account> Accounts => _accounts.Values;

    public bool TryGet(string number, out Account account)
    {
        ArgumentNullException.ThrowIfNull(number);
        if (_accounts.TryGetValue(number, out var found))
        {
            account = found;
            return true;
        }

        account = null!;
        return false;
    }
}
