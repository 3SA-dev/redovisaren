using Redovisaren.Core;
using Redovisaren.Core.Entries;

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

    /// <summary>Settings with the name and FO-nummer from the fields, and the rest as given.</summary>
    public CompanySettings Settings(VatAccounts vat, IReadOnlyList<PaymentMethod> paymentMethods) =>
        new(Name.Trim(), string.IsNullOrWhiteSpace(BusinessId) ? null : BusinessId.Trim(), vat, paymentMethods);

    /// <summary>Shows next to the fields the errors that are about them.</summary>
    public void ShowErrors(IEnumerable<SettingsError> errors) =>
        NameError = errors.Where(e => e.Kind == SettingsErrorKind.MissingCompanyName).Select(Texts.SettingsError).FirstOrDefault();
}
