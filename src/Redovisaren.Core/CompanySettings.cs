using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;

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
/// <param name="Templates">The templates for receipts that come back, in the order they were first saved.</param>
/// <param name="Invoicing">What the invoices need, or null until the owner fills it in.</param>
public sealed record CompanySettings(
    string CompanyName,
    string? BusinessId,
    VatAccounts Vat,
    IReadOnlyList<PaymentMethod> PaymentMethods,
    IReadOnlyList<EntryTemplate> Templates,
    InvoiceSettings? Invoicing = null)
{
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
        var index = TemplateIndex(template.Name);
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

    /// <summary>The place in the list of the template with a name (see <see cref="SameName"/>), counted from 0, or -1.</summary>
    internal int TemplateIndex(string name) => Templates.ToList().FindIndex(template => SameName(template.Name, name));

    /// <summary>
    /// Whether two names in one list, such as the names of two payment methods, count as the same. Case and the spaces
    /// around a name do not count, so that two names in a list never differ only by them.
    /// </summary>
    internal static bool SameName(string first, string second) =>
        StringComparer.CurrentCultureIgnoreCase.Equals(first.Trim(), second.Trim());
}
