using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

public static class AccountChoice
{
    /// <summary>
    /// The active accounts of a chart, the ones that new vouchers and the settings can use, ordered by number and shown as
    /// "1910 Bankkonto".
    /// </summary>
    public static IReadOnlyList<Choice<string>> ActiveIn(ChartOfAccounts chart) =>
        [.. chart.Accounts.Where(a => a.IsActive).Select(a => new Choice<string>(a.Number, Texts.Account(a)))];
}
