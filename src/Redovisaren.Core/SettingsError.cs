namespace Redovisaren.Core;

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
