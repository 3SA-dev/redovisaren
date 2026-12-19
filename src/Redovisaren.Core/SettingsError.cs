namespace Redovisaren.Core;

/// <summary>Why company settings cannot be used. The user interface turns these into Swedish text.</summary>
public enum SettingsErrorKind
{
    /// <summary>The company, a payment method or a template has no name.</summary>
    MissingName,

    /// <summary>A payment method or a template has the name of an earlier one (see <see cref="CompanySettings.SameName"/>).</summary>
    DuplicateName,

    /// <summary>A VAT account, a payment method or a template points to an account that does not exist.</summary>
    UnknownAccount,

    /// <summary>
    /// A VAT account, a payment method or a template points to an inactive account, which new vouchers cannot use.
    /// </summary>
    InactiveAccount,

    /// <summary>At least one payment method is needed to book anything.</summary>
    NoPaymentMethods,

    /// <summary>
    /// A template's VAT code does not fit the type of its account, such as VAT on sales on a cost account (see
    /// <see cref="Entries.EntryVat.Fits"/>), so every receipt filled in from it would be refused.
    /// </summary>
    VatCodeDoesNotFitAccount,
}

/// <summary>The part of the company settings that an error is about, so that a form can show the error next to it.</summary>
public enum SettingsPart
{
    /// <summary>The company's name and FO-nummer.</summary>
    Company,

    /// <summary>The accounts of input and output VAT.</summary>
    VatAccounts,

    PaymentMethods,

    Templates,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="Part">What the error is about.</param>
/// <param name="Index">
/// The payment method or the template concerned, counted from 0, or null for an error about the whole list or about
/// another part.
/// </param>
/// <param name="AccountNumber">The account concerned, when the error is about an account.</param>
public sealed record SettingsError(SettingsErrorKind Kind, SettingsPart Part, int? Index = null, string? AccountNumber = null);
