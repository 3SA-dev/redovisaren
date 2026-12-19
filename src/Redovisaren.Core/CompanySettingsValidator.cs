using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;

namespace Redovisaren.Core;

public static class CompanySettingsValidator
{
    /// <summary>
    /// Everything that stops the settings from being used with a chart, part by part in the order of the settings: the
    /// company, the VAT accounts, the payment methods and the templates.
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
        errors.AddRange(TemplateVatErrors(chart, settings.Templates));
        return errors;
    }

    /// <summary>
    /// What a change breaks: the errors of the settings and the chart after the change (see <see cref="Validate"/>) that
    /// the settings did not already have with the chart before it. Settings that were already wrong, such as a template
    /// saved before its VAT code had to fit its account, would otherwise stop every change, with a message about
    /// something else.
    /// </summary>
    public static IReadOnlyList<SettingsError> NewErrors(
        CompanySettings settings, ChartOfAccounts chart, CompanySettings changedSettings, ChartOfAccounts changedChart)
    {
        var wrongAlready = Validate(settings, chart).Select(error => KeyOf(error, settings)).ToHashSet();
        return [.. Validate(changedSettings, changedChart).Where(error => !wrongAlready.Contains(KeyOf(error, changedSettings)))];
    }

    /// <summary>
    /// What tells an error apart from the others: the error, with the payment method or the template that it is about
    /// in place of the row's place in its list, which changes when a row before it is removed.
    /// </summary>
    private static (SettingsError Error, object? Row) KeyOf(SettingsError error, CompanySettings settings) => error switch
    {
        { Part: SettingsPart.PaymentMethods, Index: { } index } => (error with { Index = null }, settings.PaymentMethods[index]),
        { Part: SettingsPart.Templates, Index: { } index } => (error with { Index = null }, settings.Templates[index]),
        _ => (error, null),
    };

    /// <summary>
    /// A template's VAT code must fit the type of its account (see <see cref="EntryVat.Fits"/>), or every receipt filled
    /// in from it would be refused. An account that is not in the chart is an error of its own.
    /// </summary>
    private static IEnumerable<SettingsError> TemplateVatErrors(ChartOfAccounts chart, IReadOnlyList<EntryTemplate> templates)
    {
        for (var i = 0; i < templates.Count; i++)
        {
            var template = templates[i];
            if (chart.TryGet(template.AccountNumber, out var account) && !EntryVat.Fits(template.VatCode, account.Type))
            {
                yield return new SettingsError(SettingsErrorKind.VatCodeDoesNotFitAccount, SettingsPart.Templates, i, template.AccountNumber);
            }
        }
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
