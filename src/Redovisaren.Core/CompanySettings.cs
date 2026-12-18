using Redovisaren.Core.Entries;

namespace Redovisaren.Core;

/// <summary>
/// A way money moves in or out: from the company's bank account, from the owner's own pocket
/// (which becomes a loan to the company), from the Stripe balance and so on. Each points to an
/// account, and the owner decides which ones exist.
/// </summary>
/// <param name="Name">What the owner calls it, for example "Bolagets bankkonto".</param>
/// <param name="AccountNumber">The account the money moves through.</param>
public sealed record PaymentMethod(string Name, string AccountNumber);

/// <summary>Facts about the company and the owner's bookkeeping choices. All of it can be changed.</summary>
/// <param name="CompanyName">The company's name.</param>
/// <param name="BusinessId">FO-nummer (Y-tunnus), if given.</param>
/// <param name="Vat">The accounts where VAT is booked.</param>
/// <param name="PaymentMethods">The ways money moves, in the order the owner wants them offered.</param>
public sealed record CompanySettings(
    string CompanyName,
    string? BusinessId,
    VatAccounts Vat,
    IReadOnlyList<PaymentMethod> PaymentMethods)
{
    /// <summary>The templates for receipts that come back, in the order they were first saved.</summary>
    public IReadOnlyList<EntryTemplate> Templates { get; init; } = [];

    /// <summary>The template with a name (see <see cref="SameName"/>), or null.</summary>
    public EntryTemplate? TemplateNamed(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Templates.FirstOrDefault(template => SameName(template.Name, name));
    }

    /// <summary>
    /// The payment method that a template's money goes through: the first that goes through the template's counter
    /// account, or null when none does any longer.
    /// </summary>
    public PaymentMethod? PaymentMethodOf(EntryTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return PaymentMethods.FirstOrDefault(method => method.AccountNumber == template.CounterAccountNumber);
    }

    /// <summary>
    /// The settings with a template saved: in place of the template with the same name, which keeps its place in the
    /// list, or last.
    /// </summary>
    public CompanySettings WithTemplate(EntryTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        var templates = Templates.ToList();
        var index = templates.FindIndex(existing => SameName(existing.Name, template.Name));
        if (index < 0)
        {
            templates.Add(template);
        }
        else
        {
            templates[index] = template;
        }

        return this with { Templates = templates };
    }

    /// <summary>
    /// Whether two names in one list, such as the names of two payment methods, count as the same. Case and the spaces
    /// around a name do not count, so that two names in a list never differ only by them.
    /// </summary>
    internal static bool SameName(string first, string second) =>
        StringComparer.CurrentCultureIgnoreCase.Equals(first.Trim(), second.Trim());
}

/// <summary>Why company settings cannot be used. The user interface turns these into Swedish text.</summary>
public enum SettingsErrorKind
{
    MissingCompanyName,

    /// <summary>A VAT account, a payment method or a template points to an account that does not exist.</summary>
    UnknownAccount,

    /// <summary>
    /// A VAT account, a payment method or a template points to an inactive account, which new vouchers cannot use.
    /// </summary>
    InactiveAccount,

    /// <summary>At least one payment method is needed to book anything.</summary>
    NoPaymentMethods,

    MissingPaymentMethodName,
    DuplicatePaymentMethodName,
    MissingTemplateName,
    DuplicateTemplateName,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="AccountNumber">The account concerned, when the error is about an account.</param>
/// <param name="PaymentMethodIndex">The payment method concerned, counted from 0.</param>
/// <param name="TemplateIndex">The template concerned, counted from 0.</param>
public sealed record SettingsError(
    SettingsErrorKind Kind,
    string? AccountNumber = null,
    int? PaymentMethodIndex = null,
    int? TemplateIndex = null);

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
