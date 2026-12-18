using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Entries;

/// <summary>
/// A receipt that comes back, such as the office rent or a monthly fee, saved so that the next one can be filled in
/// from it. The date and the documents are each receipt's own, so they are added every time.
/// </summary>
/// <param name="Name">What the owner calls it, which is also the description it fills in, for example "Kontorshyra".</param>
/// <param name="AccountNumber">The cost or income account.</param>
/// <param name="CounterAccountNumber">The account of the payment method: where the money went from or came to.</param>
/// <param name="VatCode">How VAT applies.</param>
/// <param name="RateKind">Which VAT rate applies. The rate itself is the one on the date of each voucher.</param>
/// <param name="Amount">The amount, when it is the same every time, or null when it is typed every time.</param>
public sealed record EntryTemplate(
    string Name,
    string AccountNumber,
    string CounterAccountNumber,
    VatCode VatCode,
    VatRateKind RateKind,
    Money? Amount);
