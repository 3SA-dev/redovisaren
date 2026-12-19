namespace Redovisaren.Core.Vat;

/// <summary>The accounts where VAT is booked. They are settings, not fixed numbers.</summary>
/// <param name="InputVatAccount">Ingående moms: VAT the company deducts.</param>
/// <param name="OutputVatAccount">Utgående moms: VAT the company owes.</param>
public sealed record VatAccounts(string InputVatAccount, string OutputVatAccount)
{
    /// <summary>The account where a line of VAT is booked: deductible VAT on the input VAT account, VAT owed on the output VAT account.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The line is the base of the VAT, which is on the cost or income account.</exception>
    public string AccountFor(VatLineRole role) => role switch
    {
        VatLineRole.InputVat => InputVatAccount,
        VatLineRole.OutputVat => OutputVatAccount,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Only a line of VAT is booked on a VAT account."),
    };
}
