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

    /// <summary>A VAT account or a payment method points to an account that does not exist.</summary>
    UnknownAccount,

    /// <summary>A VAT account or a payment method points to an inactive account, which new vouchers cannot use.</summary>
    InactiveAccount,

    /// <summary>At least one payment method is needed to book anything.</summary>
    NoPaymentMethods,

    MissingPaymentMethodName,
    DuplicatePaymentMethodName,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="AccountNumber">The account concerned, when the error is about an account.</param>
/// <param name="PaymentMethodIndex">The payment method concerned, counted from 0.</param>
public sealed record SettingsError(SettingsErrorKind Kind, string? AccountNumber = null, int? PaymentMethodIndex = null);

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

        if (settings.PaymentMethods.Count == 0)
        {
            errors.Add(new SettingsError(SettingsErrorKind.NoPaymentMethods));
        }

        for (var i = 0; i < settings.PaymentMethods.Count; i++)
        {
            var method = settings.PaymentMethods[i];
            var earlierNames = settings.PaymentMethods.Take(i).Select(earlier => earlier.Name);
            if (NameError(method.Name, earlierNames, SettingsErrorKind.MissingPaymentMethodName, SettingsErrorKind.DuplicatePaymentMethodName) is { } kind)
            {
                errors.Add(new SettingsError(kind, PaymentMethodIndex: i));
            }

            if (AccountError(chart, method.AccountNumber) is { } error)
            {
                errors.Add(error with { PaymentMethodIndex = i });
            }
        }

        return errors;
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
