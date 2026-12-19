using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A row with a debit and a credit field as the owner types them, and an error shown under the row. The opening
/// balances and the Fri tab of a voucher are made of such rows.
/// </summary>
public abstract class DebitCreditRow : ObservableObject
{
    public string Debit
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string Credit
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    public string? Error
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Whether nothing is typed in either column.</summary>
    public bool HasNoAmount => string.IsNullOrWhiteSpace(Debit) && string.IsNullOrWhiteSpace(Credit);

    /// <summary>Reads the row's amount, a debit above zero and a credit below, or says under the row why it cannot be read.</summary>
    /// <returns>Whether the amount could be read. A row without amounts is read as zero.</returns>
    public bool TryReadAmount(out Money amount)
    {
        var error = DebitCredit.Read(Debit, Credit, out amount);
        Error = error is { } kind ? Texts.DebitCreditError(kind) : null;
        return error is null;
    }
}
