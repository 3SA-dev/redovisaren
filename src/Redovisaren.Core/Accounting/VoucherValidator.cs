namespace Redovisaren.Core.Accounting;

/// <summary>Checks the rules every voucher must meet before it is booked.</summary>
public static class VoucherValidator
{
    public static IReadOnlyList<VoucherError> Validate(VoucherDraft draft, ChartOfAccounts chart, FiscalYear fiscalYear)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(fiscalYear);

        var errors = new List<VoucherError>();

        if (fiscalYear.IsLocked)
        {
            errors.Add(new VoucherError(VoucherErrorKind.FiscalYearLocked));
        }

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

            if (!chart.TryGet(line.AccountNumber, out var account))
            {
                errors.Add(new VoucherError(VoucherErrorKind.UnknownAccount, LineIndex: i, AccountNumber: line.AccountNumber));
            }
            else if (!account.IsActive)
            {
                errors.Add(new VoucherError(VoucherErrorKind.InactiveAccount, LineIndex: i, AccountNumber: line.AccountNumber));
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
