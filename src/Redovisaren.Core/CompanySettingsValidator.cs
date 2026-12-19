using Redovisaren.Core.Accounting;

namespace Redovisaren.Core;

public static class CompanySettingsValidator
{
    /// <summary>
    /// Everything that stops the settings from being used with a chart, in the order of the settings: the company, the
    /// VAT accounts, the payment methods and the templates.
    /// </summary>
    public static IReadOnlyList<SettingsError> Validate(CompanySettings settings, ChartOfAccounts chart)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(chart);
        var errors = new List<SettingsError>();

        if (string.IsNullOrWhiteSpace(settings.CompanyName))
        {
            errors.Add(new SettingsError(SettingsErrorKind.MissingName, SettingsPart.Company));
        }

        errors.AddRange(AccountErrors(
            chart, SettingsPart.VatAccounts, index: null, [settings.Vat.InputVatAccount, settings.Vat.OutputVatAccount]));

        // At least one payment method is needed to book anything.
        if (settings.PaymentMethods.Count == 0)
        {
            errors.Add(new SettingsError(SettingsErrorKind.NoPaymentMethods, SettingsPart.PaymentMethods));
        }

        errors.AddRange(RowErrors(
            chart,
            SettingsPart.PaymentMethods,
            [.. settings.PaymentMethods.Select(method => (method.Name, new[] { method.AccountNumber }))]));
        errors.AddRange(RowErrors(
            chart,
            SettingsPart.Templates,
            [.. settings.Templates.Select(template => (template.Name, new[] { template.AccountNumber, template.CounterAccountNumber }))]));
        return errors;
    }

    /// <summary>
    /// Each row of a list, such as a payment method, needs a name of its own, and accounts that can be used, since
    /// vouchers are booked on them.
    /// </summary>
    private static IEnumerable<SettingsError> RowErrors(ChartOfAccounts chart, SettingsPart part, IReadOnlyList<(string Name, string[] Accounts)> rows)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var (name, accounts) = rows[i];
            if (NameError(name, rows.Take(i).Select(earlier => earlier.Name)) is { } kind)
            {
                yield return new SettingsError(kind, part, i);
            }

            foreach (var error in AccountErrors(chart, part, i, accounts))
            {
                yield return error;
            }
        }
    }

    /// <summary>
    /// Why a name in a list cannot be used: it is missing, or an earlier name in the list is the same (see
    /// <see cref="CompanySettings.SameName"/>). Null for a name that can be used.
    /// </summary>
    private static SettingsErrorKind? NameError(string name, IEnumerable<string> earlierNames)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return SettingsErrorKind.MissingName;
        }

        return earlierNames.Any(earlier => CompanySettings.SameName(earlier, name)) ? SettingsErrorKind.DuplicateName : null;
    }

    /// <summary>An account in the settings must exist and be active, since new vouchers are booked on it.</summary>
    private static IEnumerable<SettingsError> AccountErrors(ChartOfAccounts chart, SettingsPart part, int? index, IEnumerable<string> numbers)
    {
        foreach (var number in numbers)
        {
            if (!chart.TryGet(number, out var account))
            {
                yield return new SettingsError(SettingsErrorKind.UnknownAccount, part, index, number);
            }
            else if (!account.IsActive)
            {
                yield return new SettingsError(SettingsErrorKind.InactiveAccount, part, index, number);
            }
        }
    }
}
