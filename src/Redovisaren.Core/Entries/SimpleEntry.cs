using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Entries;

public enum EntryDirection
{
    /// <summary>Money goes out: a cost, or something the company buys.</summary>
    Expense,

    /// <summary>Money comes in: a sale or other income.</summary>
    Income,
}

/// <summary>Which way the money of an entry moves, decided by the account the entry is booked on.</summary>
public static class EntryDirections
{
    /// <summary>
    /// Money comes in on a revenue account and goes out on any other, such as a cost or a software licence
    /// kept as an asset. Money that comes in on another account, such as a loan from the owner, is no receipt
    /// and is booked as a free voucher.
    /// </summary>
    public static EntryDirection For(AccountType type) => type == AccountType.Revenue ? EntryDirection.Income : EntryDirection.Expense;
}

/// <summary>
/// One everyday event with one VAT rate, as a person describes it: "I paid 12,55 € for office
/// supplies with my own card". <see cref="SimpleEntryBuilder"/> turns it into voucher lines.
/// </summary>
/// <param name="Date">The date of the event, which also decides the VAT rate.</param>
/// <param name="Description">What the event was.</param>
/// <param name="Direction">Whether money goes out or comes in.</param>
/// <param name="Amount">
/// The amount paid or received. For <see cref="VatCode.DomesticPurchase"/> and
/// <see cref="VatCode.DomesticSale"/> this includes VAT. For
/// <see cref="VatCode.ForeignServicePurchase"/> it is the invoice amount, which has no Finnish VAT.
/// A negative amount is a refund or credit note.
/// </param>
/// <param name="AccountNumber">The cost or income account.</param>
/// <param name="CounterAccountNumber">
/// Where the money went from or to: the bank account, the owner's loan to the company, the
/// Stripe balance, and so on.
/// </param>
/// <param name="VatCode">How VAT applies.</param>
/// <param name="RateKind">Which VAT rate applies. Ignored for <see cref="VatCode.None"/>.</param>
/// <param name="VatAmount">
/// The VAT printed on the receipt, when it differs from the computed amount by rounding. Only for
/// domestic purchases and sales; when omitted the VAT is computed.
/// </param>
public sealed record SimpleEntry(
    DateOnly Date,
    string Description,
    EntryDirection Direction,
    Money Amount,
    string AccountNumber,
    string CounterAccountNumber,
    VatCode VatCode,
    VatRateKind RateKind = VatRateKind.General,
    Money? VatAmount = null);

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
