using Redovisaren.Core.Entries;

namespace Redovisaren.Core;

public static class CompanySettingsValidator
{
    public static IReadOnlyList<SettingsError> Validate(CompanySettings settings, Accounting.ChartOfAccounts chart)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(chart);
        var errors = new List<SettingsError>();

        if (string.IsNullOrWhiteSpace(settings.CompanyName))
        {
            errors.Add(new SettingsError(SettingsErrorKind.MissingCompanyName));
        }

        foreach (var account in new[] { settings.Vat.InputVatAccount, settings.Vat.OutputVatAccount })
        {
            if (AccountError(chart, account) is { } error)
            {
                errors.Add(error);
            }
        }

        errors.AddRange(PaymentMethodErrors(settings.PaymentMethods, chart));
        errors.AddRange(TemplateErrors(settings.Templates, chart));
        return errors;
    }

    /// <summary>
    /// At least one payment method is needed to book anything. Each needs a name of its own, and an account that can
    /// be used, since vouchers are booked on it.
    /// </summary>
    private static IEnumerable<SettingsError> PaymentMethodErrors(IReadOnlyList<PaymentMethod> methods, Accounting.ChartOfAccounts chart)
    {
        if (methods.Count == 0)
        {
            yield return new SettingsError(SettingsErrorKind.NoPaymentMethods);
        }

        for (var i = 0; i < methods.Count; i++)
        {
            var method = methods[i];
            var earlierNames = methods.Take(i).Select(earlier => earlier.Name);
            if (NameError(method.Name, earlierNames, SettingsErrorKind.MissingPaymentMethodName, SettingsErrorKind.DuplicatePaymentMethodName) is { } kind)
            {
                yield return new SettingsError(kind, PaymentMethodIndex: i);
            }

            if (AccountError(chart, method.AccountNumber) is { } error)
            {
                yield return error with { PaymentMethodIndex = i };
            }
        }
    }

    /// <summary>
    /// A template needs a name of its own, and accounts that can be used like the other accounts in the settings,
    /// since vouchers are booked on them.
    /// </summary>
    private static IEnumerable<SettingsError> TemplateErrors(IReadOnlyList<EntryTemplate> templates, Accounting.ChartOfAccounts chart)
    {
        for (var i = 0; i < templates.Count; i++)
        {
            var template = templates[i];
            var earlierNames = templates.Take(i).Select(earlier => earlier.Name);
            if (NameError(template.Name, earlierNames, SettingsErrorKind.MissingTemplateName, SettingsErrorKind.DuplicateTemplateName) is { } kind)
            {
                yield return new SettingsError(kind, TemplateIndex: i);
            }

            foreach (var account in new[] { template.AccountNumber, template.CounterAccountNumber })
            {
                if (AccountError(chart, account) is { } error)
                {
                    yield return error with { TemplateIndex = i };
                }
            }
        }
    }

    /// <summary>
    /// Why a name in a list, such as the name of a payment method, cannot be used: it is missing, or an earlier name in
    /// the list is the same (see <see cref="CompanySettings.SameName"/>). Null for a name that can be used.
    /// </summary>
    private static SettingsErrorKind? NameError(string name, IEnumerable<string> earlierNames, SettingsErrorKind missing, SettingsErrorKind duplicate)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return missing;
        }

        return earlierNames.Any(earlier => CompanySettings.SameName(earlier, name)) ? duplicate : null;
    }

    /// <summary>An account in the settings must exist and be active, since new vouchers are booked on it.</summary>
    private static SettingsError? AccountError(Accounting.ChartOfAccounts chart, string number)
    {
        if (!chart.TryGet(number, out var account))
        {
            return new SettingsError(SettingsErrorKind.UnknownAccount, number);
        }

        return account.IsActive ? null : new SettingsError(SettingsErrorKind.InactiveAccount, number);
    }
}
