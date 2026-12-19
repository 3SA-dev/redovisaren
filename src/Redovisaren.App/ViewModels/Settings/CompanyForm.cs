using Redovisaren.Core;
using Redovisaren.Core.Entries;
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

    /// <summary>Settings with the name and FO-nummer from the fields, and the rest as given.</summary>
    public CompanySettings Settings(VatAccounts vat, IReadOnlyList<PaymentMethod> paymentMethods, IReadOnlyList<EntryTemplate> templates) =>
        new(Name.Trim(), string.IsNullOrWhiteSpace(BusinessId) ? null : BusinessId.Trim(), vat, paymentMethods, templates);

    /// <summary>Shows next to the fields the errors that are about them.</summary>
    /// <returns>The other errors, which the page shows elsewhere.</returns>
    public IReadOnlyList<SettingsError> ShowErrors(IReadOnlyList<SettingsError> errors)
    {
        NameError = errors.Where(IsAboutTheFields).Select(Texts.SettingsError).FirstOrDefault();
        return [.. errors.Where(e => !IsAboutTheFields(e))];
    }

    private static bool IsAboutTheFields(SettingsError error) => error.Kind == SettingsErrorKind.MissingCompanyName;
}
