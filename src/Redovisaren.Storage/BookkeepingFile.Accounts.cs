using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.Storage;

// The chart of accounts.
public sealed partial class BookkeepingFile
{
    /// <summary>
    /// The company's accounts. In a copy from before the lines of the bokslut, which is read without being upgraded, no
    /// account has a line.
    /// </summary>
    public ChartOfAccounts Chart()
    {
        var line = FileHas(Schema.FirstVersionWithStatementLines) ? "statement_line" : "NULL";
        return new(Query(
            $"SELECT number, name, type, is_active, {line} FROM account",
            row => new Account(
                row.GetString(0),
                row.GetString(1),
                ParseEnum<AccountType>(row.GetString(2)),
                row.GetBoolean(3),
                row.IsDBNull(4) ? null : ParseEnum<StatementLine>(row.GetString(4)))));
    }

    /// <summary>Adds an account.</summary>
    /// <exception cref="ArgumentException">An account with the same number already exists.</exception>
    public void AddAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        RequireFreeNumber(Chart(), account);
        Write(transaction => InsertAccount(transaction, account));
    }

    /// <summary>
    /// Whether something is booked on the account in any fiscal year: a voucher line or an opening
    /// balance. A used account keeps its number and type and stays in the chart, so that what is
    /// booked on it keeps its meaning.
    /// </summary>
    public bool IsAccountUsed(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        return Query(
            "SELECT EXISTS (SELECT 1 FROM used_account WHERE account_number = $number)",
            row => row.GetBoolean(0),
            ("$number", number)).Single();
    }

    /// <summary>
    /// Changes an account: its name, whether it is active and its line of the bokslut, and while it is unused also its
    /// number and type. Settings that use the account follow it to its new number. On errors nothing is written.
    /// </summary>
    /// <param name="number">The account's number before the change.</param>
    /// <param name="changed">The account as it should be.</param>
    /// <returns>
    /// What the change would break in the company settings: an account they use stays active, and keeps a type that the
    /// VAT codes of its templates fit.
    /// </returns>
    /// <exception cref="ArgumentException">There is no such account, or another account has the new number.</exception>
    /// <exception cref="InvalidOperationException">The account is used, and the change would give it another number or type.</exception>
    public IReadOnlyList<SettingsError> UpdateAccount(string number, Account changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        var (chart, existing) = RequireAccount(number);
        RequireFreeNumber(chart, changed, replacing: number);
        if ((changed.Number != number || changed.Type != existing.Type) && IsAccountUsed(number))
        {
            throw new InvalidOperationException($"Account {number} is used, so its number and type cannot change.");
        }

        // The file moves the settings to a new number by itself (see Schema), so a new number cannot
        // break them. They are checked against the changed account under its present number.
        var asChanged = new Account(number, changed.Name, changed.Type, changed.IsActive, changed.Line);
        var chartAfterChange = new ChartOfAccounts(chart.Accounts.Select(a => a.Number == number ? asChanged : a));
        var errors = CompanySettingsValidator.ChartChangeErrors(Settings(), chart, chartAfterChange);
        return WriteIfNoErrors(errors, transaction => Execute(
            transaction,
            """
            UPDATE account SET number = $number, name = $name, type = $type, is_active = $active, statement_line = $line
            WHERE number = $old_number
            """,
            [.. AccountParameters(changed), ("$old_number", number)]));
    }

    /// <summary>Removes an unused account, for example one added by mistake. On errors nothing is written.</summary>
    /// <returns>What removing it would break in the company settings: an account they use stays.</returns>
    /// <exception cref="ArgumentException">There is no such account.</exception>
    /// <exception cref="InvalidOperationException">The account is used (see <see cref="IsAccountUsed"/>).</exception>
    public IReadOnlyList<SettingsError> RemoveAccount(string number)
    {
        var (chart, _) = RequireAccount(number);
        if (IsAccountUsed(number))
        {
            throw new InvalidOperationException($"Account {number} is used, so it cannot be removed.");
        }

        var chartAfterChange = new ChartOfAccounts(chart.Accounts.Where(a => a.Number != number));
        var errors = CompanySettingsValidator.ChartChangeErrors(Settings(), chart, chartAfterChange);
        return WriteIfNoErrors(
            errors,
            transaction => Execute(transaction, "DELETE FROM account WHERE number = $number", ("$number", number)));
    }

    private void InsertAccount(SqliteTransaction transaction, Account account) => Execute(
        transaction,
        "INSERT INTO account (number, name, type, is_active, statement_line) VALUES ($number, $name, $type, $active, $line)",
        AccountParameters(account));

    /// <summary>The values of an account's row, as the statements that write the row name them.</summary>
    private static (string Name, object? Value)[] AccountParameters(Account account) =>
    [
        ("$number", account.Number),
        ("$name", account.Name),
        ("$type", account.Type.ToString()),
        ("$active", account.IsActive),
        ("$line", account.Line?.ToString()),
    ];

    /// <summary>Makes sure that no other account in the chart has the number of <paramref name="account"/>.</summary>
    /// <param name="replacing">The account that is being changed, which may keep its number.</param>
    /// <exception cref="ArgumentException">Another account has the number.</exception>
    private static void RequireFreeNumber(ChartOfAccounts chart, Account account, string? replacing = null)
    {
        if (chart.IsNumberTaken(account.Number, replacing))
        {
            throw new ArgumentException($"Account {account.Number} already exists.", nameof(account));
        }
    }

    /// <summary>The chart, and the account in it with a number.</summary>
    /// <exception cref="ArgumentException">There is no such account.</exception>
    private (ChartOfAccounts Chart, Account Account) RequireAccount(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        var chart = Chart();
        return chart.TryGet(number, out var account)
            ? (chart, account)
            : throw new ArgumentException($"There is no account {number}.", nameof(number));
    }
}
