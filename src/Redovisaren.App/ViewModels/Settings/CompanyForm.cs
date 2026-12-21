using Redovisaren.Core;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;

namespace Redovisaren.App.ViewModels;

/// <summary>The company's name and FO-nummer as the user types them, in a new file and in the settings.</summary>
public sealed class CompanyForm : ObservableObject
{
    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string BusinessId
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? NameError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Why the FO-nummer cannot be used, which is only when the company makes invoices.</summary>
    public string? BusinessIdError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Settings with the name and FO-nummer from the fields, and the rest as given.</summary>
    /// <param name="invoicing">The invoicing, or null when the company makes no invoices with the program, as in a new file.</param>
    public CompanySettings Settings(
        VatAccounts vat, IReadOnlyList<PaymentMethod> paymentMethods, IReadOnlyList<EntryTemplate> templates, InvoiceSettings? invoicing = null) =>
        new(Name.Trim(), string.IsNullOrWhiteSpace(BusinessId) ? null : BusinessId.Trim(), vat, paymentMethods, templates, invoicing);

    /// <summary>Shows next to the fields the errors that are about them. The page shows the others elsewhere.</summary>
    public void ShowErrors(IReadOnlyList<SettingsError> errors)
    {
        NameError = Texts.FirstSettingsError(errors, e => e is { Part: SettingsPart.Company, Kind: SettingsErrorKind.MissingName });
        BusinessIdError = Texts.FirstSettingsError(errors, e => e is { Part: SettingsPart.Company, Kind: SettingsErrorKind.InvalidBusinessId });
    }
}
