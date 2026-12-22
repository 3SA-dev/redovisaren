namespace Redovisaren.Core.Accounting;

/// <summary>
/// The accounts a company uses. Which accounts exist is the owner's choice: nothing in the
/// program assumes a particular account number.
/// </summary>
public sealed class ChartOfAccounts
{
    private readonly SortedDictionary<string, Account> _accounts = new(NumberOrder);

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

    /// <summary>
    /// The order of account numbers in the whole program: character by character, so that it never depends on the
    /// computer's language settings.
    /// </summary>
    public static StringComparer NumberOrder { get; } = StringComparer.Ordinal;

    /// <summary>All accounts, ordered by account number.</summary>
    public IEnumerable<Account> Accounts => _accounts.Values;

    /// <summary>
    /// The active accounts, ordered by account number: the ones that new vouchers and the settings can use. An inactive
    /// account keeps what is booked on it but takes nothing new.
    /// </summary>
    public IEnumerable<Account> ActiveAccounts => Accounts.Where(account => account.IsActive);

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

    /// <summary>
    /// What stops an account with this number and name from being added to the chart, or from
    /// taking the place of the account <paramref name="replacing"/>, which may keep its own number.
    /// </summary>
    public IReadOnlyList<AccountErrorKind> CheckAccount(string? number, string? name, string? replacing = null)
    {
        List<AccountErrorKind> errors = [.. Account.Check(number, name)];
        if (number is not null && IsNumberTaken(number, replacing))
        {
            errors.Add(AccountErrorKind.NumberInUse);
        }

        return errors;
    }

    /// <summary>
    /// Whether an account in the chart has the number, other than the account <paramref name="replacing"/>, which may
    /// keep its own number.
    /// </summary>
    public bool IsNumberTaken(string number, string? replacing = null)
    {
        ArgumentNullException.ThrowIfNull(number);
        return number != replacing && _accounts.ContainsKey(number);
    }
}
