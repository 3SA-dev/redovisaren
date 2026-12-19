using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>An active account to choose in a list, shown as "1910 Bankkonto".</summary>
public sealed record AccountChoice(string Number, string Text)
{
    /// <summary>The active accounts of a chart, the ones that new vouchers and the settings can use, ordered by number.</summary>
    public static IReadOnlyList<AccountChoice> ActiveIn(ChartOfAccounts chart) =>
        [.. chart.Accounts.Where(a => a.IsActive).Select(a => new AccountChoice(a.Number, Texts.Account(a)))];
}
