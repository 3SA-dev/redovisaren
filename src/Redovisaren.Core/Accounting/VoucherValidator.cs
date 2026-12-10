namespace Redovisaren.Core.Accounting;

/// <summary>Checks the rules for vouchers.</summary>
public static class VoucherValidator
{
    /// <summary>
    /// The rules a new voucher must meet before it is booked: the rules in
    /// <see cref="ValidateCorrection"/>, plus active accounts.
    /// </summary>
    public static IReadOnlyList<VoucherError> Validate(VoucherDraft draft, ChartOfAccounts chart, FiscalYear fiscalYear)
    {
        var errors = ValidateCorrection(draft, chart, fiscalYear);
        for (var i = 0; i < draft.Lines.Count; i++)
        {
            var number = draft.Lines[i].AccountNumber;
            if (chart.TryGet(number, out var account) && !account.IsActive)
            {
                errors.Add(new VoucherError(VoucherErrorKind.InactiveAccount, LineIndex: i, AccountNumber: number));
            }
        }

        return errors;
    }

    /// <summary>
    /// The rules a correction must meet: the rules in <see cref="ValidateRestored"/>, plus an open
    /// fiscal year. A correction reverses lines that are already booked, so it may use accounts that
    /// have been made inactive since.
    /// </summary>
    internal static List<VoucherError> ValidateCorrection(VoucherDraft draft, ChartOfAccounts chart, FiscalYear fiscalYear)
    {
        var errors = ValidateRestored(draft, chart, fiscalYear);
        if (fiscalYear.IsLocked)
        {
            errors.Add(new VoucherError(VoucherErrorKind.FiscalYearLocked));
        }

        return errors;
    }

    /// <summary>
    /// The rules a booked voucher keeps meeting for good. A voucher booked earlier is checked only
    /// against these, since its fiscal year may have been locked and its accounts made inactive since.
    /// </summary>
    internal static List<VoucherError> ValidateRestored(VoucherDraft draft, ChartOfAccounts chart, FiscalYear fiscalYear)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(fiscalYear);

        var errors = new List<VoucherError>();

        if (!fiscalYear.Contains(draft.Date))
        {
            errors.Add(new VoucherError(VoucherErrorKind.DateOutsideFiscalYear));
        }

        if (string.IsNullOrWhiteSpace(draft.Description))
        {
            errors.Add(new VoucherError(VoucherErrorKind.MissingDescription));
        }

        // Double-entry bookkeeping: at least one debit and one credit line (CLAUDE.md rule 5).
        if (draft.Lines.Count < 2)
        {
            errors.Add(new VoucherError(VoucherErrorKind.TooFewLines));
        }

        for (var i = 0; i < draft.Lines.Count; i++)
        {
            var line = draft.Lines[i];
            if (line.Amount.IsZero)
            {
                errors.Add(new VoucherError(VoucherErrorKind.ZeroAmountLine, LineIndex: i));
            }

            if (!chart.TryGet(line.AccountNumber, out _))
            {
                errors.Add(new VoucherError(VoucherErrorKind.UnknownAccount, LineIndex: i, AccountNumber: line.AccountNumber));
            }
        }

        var difference = Money.Sum(draft.Lines.Select(l => l.Amount));
        if (!difference.IsZero)
        {
            errors.Add(new VoucherError(VoucherErrorKind.Unbalanced, Difference: difference));
        }

        return errors;
    }
}
