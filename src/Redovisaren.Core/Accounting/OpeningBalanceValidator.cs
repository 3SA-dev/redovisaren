namespace Redovisaren.Core.Accounting;

/// <summary>Checks the rules for opening balances (ingående balanser).</summary>
internal static class OpeningBalanceValidator
{
    /// <summary>
    /// The rules new opening balances must meet: the rules in <see cref="ValidateRestored"/>, plus an
    /// open fiscal year and no new balance on an inactive account.
    /// </summary>
    /// <param name="balances">The new balances, without zeros.</param>
    /// <param name="current">The balances they replace.</param>
    public static List<OpeningBalanceError> Validate(
        IReadOnlyDictionary<string, Money> balances,
        IReadOnlyDictionary<string, Money> current,
        ChartOfAccounts chart,
        FiscalYear fiscalYear)
    {
        var errors = ValidateRestored(balances, chart);
        if (fiscalYear.IsLocked)
        {
            errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.FiscalYearLocked));
        }

        foreach (var (number, amount) in balances)
        {
            // An account made inactive keeps the balance it has, so that the other balances can still be saved,
            // just as a voucher on it can still be corrected. It gets no new or changed balance.
            if (chart.TryGet(number, out var account) && !account.IsActive && current.GetValueOrDefault(number) != amount)
            {
                errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.InactiveAccount, number));
            }
        }

        return errors;
    }

    /// <summary>
    /// The rules opening balances keep meeting for good: known balance sheet accounts that add up to
    /// zero. Balances set earlier are checked only against these.
    /// </summary>
    public static List<OpeningBalanceError> ValidateRestored(IReadOnlyDictionary<string, Money> balances, ChartOfAccounts chart)
    {
        var errors = new List<OpeningBalanceError>();
        foreach (var number in balances.Keys)
        {
            if (!chart.TryGet(number, out var account))
            {
                errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.UnknownAccount, number));
            }
            else if (!account.IsBalanceSheetAccount)
            {
                errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.NotABalanceSheetAccount, number));
            }
        }

        var difference = Money.Sum(balances.Values);
        if (!difference.IsZero)
        {
            errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.Unbalanced, Difference: difference));
        }

        return errors;
    }
}
