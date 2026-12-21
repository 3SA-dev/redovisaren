using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core;

public static class CompanySettingsValidator
{
    /// <summary>
    /// Everything that stops the settings from being used with a chart, part by part in the order of the settings: the
    /// company, the VAT accounts, the payment methods, the templates and the invoicing.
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
        if (settings.Invoicing is { } invoicing)
        {
            errors.AddRange(InvoicingErrors(settings.BusinessId, invoicing, chart));
        }

        return errors;
    }

    /// <summary>
    /// What a change of the chart breaks in the settings: the errors with the changed chart (see <see cref="Validate"/>)
    /// that the settings did not have with the chart before, so that what was already wrong in them does not stop it.
    /// The settings are the same before and after, so an error that was already there is the same error, about the
    /// same row.
    /// </summary>
    public static IReadOnlyList<SettingsError> ChartChangeErrors(CompanySettings settings, ChartOfAccounts chart, ChartOfAccounts changedChart)
    {
        var wrongAlready = Validate(settings, chart);
        return [.. Validate(settings, changedChart).Where(error => !wrongAlready.Contains(error))];
    }

    /// <summary>
    /// What is wrong with the template of a name (see <see cref="Validate"/>), leaving out what is wrong with the rest of
    /// the settings.
    /// </summary>
    /// <exception cref="ArgumentException">The settings have no template with the name.</exception>
    public static IReadOnlyList<SettingsError> TemplateErrors(CompanySettings settings, ChartOfAccounts chart, string name)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(name);
        var index = settings.TemplateIndex(name);
        if (index < 0)
        {
            throw new ArgumentException($"There is no template named {name}.", nameof(name));
        }

        return [.. Validate(settings, chart).Where(error => error.Part == SettingsPart.Templates && error.Index == index)];
    }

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
    /// What the invoices need, so that each invoice has what the law asks of it (docs/regler.md, Fakturor) and is booked
    /// on accounts that fit: the FO-nummer and the address, bank details that a customer can pay to, a payment term, a
    /// first number, a revenue account for the sales and an asset account for the receivables.
    /// </summary>
    private static IEnumerable<SettingsError> InvoicingErrors(string? businessId, InvoiceSettings invoicing, ChartOfAccounts chart)
    {
        if (!IsBusinessId(businessId))
        {
            yield return new SettingsError(SettingsErrorKind.InvalidBusinessId, SettingsPart.Company);
        }

        if (string.IsNullOrWhiteSpace(invoicing.Address))
        {
            yield return new SettingsError(SettingsErrorKind.MissingAddress, SettingsPart.Invoicing);
        }

        if (!BankAccounts.IsIban(invoicing.Iban))
        {
            yield return new SettingsError(SettingsErrorKind.InvalidIban, SettingsPart.Invoicing);
        }

        if (invoicing.Bic is { } bic && !BankAccounts.IsBic(bic))
        {
            yield return new SettingsError(SettingsErrorKind.InvalidBic, SettingsPart.Invoicing);
        }

        if (invoicing.PaymentTermDays is < 0 or > InvoiceSettings.MaxPaymentTermDays)
        {
            yield return new SettingsError(SettingsErrorKind.InvalidPaymentTerm, SettingsPart.Invoicing);
        }

        if (invoicing.FirstNumber is < 1 or > InvoiceSettings.MaxFirstNumber)
        {
            yield return new SettingsError(SettingsErrorKind.InvalidFirstNumber, SettingsPart.Invoicing);
        }

        foreach (var error in AccountErrors(
            chart, SettingsPart.Invoicing, index: null, [invoicing.SalesAccountNumber, invoicing.ReceivablesAccountNumber]))
        {
            yield return error;
        }

        // An invoice books a sale with VAT on the account, as the receipt form does, so it takes the same accounts.
        if (chart.TryGet(invoicing.SalesAccountNumber, out var sales) && !EntryVat.Fits(VatCode.DomesticSale, sales.Type))
        {
            yield return new SettingsError(SettingsErrorKind.NotARevenueAccount, SettingsPart.Invoicing, AccountNumber: sales.Number);
        }

        if (chart.TryGet(invoicing.ReceivablesAccountNumber, out var receivables) && receivables.Type != AccountType.Asset)
        {
            yield return new SettingsError(SettingsErrorKind.NotAnAssetAccount, SettingsPart.Invoicing, AccountNumber: receivables.Number);
        }
    }

    /// <summary>
    /// Whether a text is written as an FO-nummer: seven digits, a hyphen and a check digit, as in 1234567-8
    /// (docs/regler.md, Fakturor). The check digit itself is not checked.
    /// </summary>
    private static bool IsBusinessId(string? text) =>
        text is { Length: 9 } && text[7] == '-' && text.Remove(7, 1).All(char.IsAsciiDigit);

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
