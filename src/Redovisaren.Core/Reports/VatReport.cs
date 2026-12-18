using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Reports;

/// <summary>A voucher's part of an amount in the VAT report.</summary>
/// <param name="Voucher">The voucher.</param>
/// <param name="Amount">Its part of the amount.</param>
public sealed record VatReportEntry(Voucher Voucher, Money Amount);

/// <summary>A field of the VAT return, with what the books of the period give for it.</summary>
/// <param name="Info">Which field it is, where it is in the return and how the program fills it in.</param>
/// <param name="Amount">
/// What to type in the field in MinSkatt, or null for a field that the program does not fill in. VAT that the company
/// owes and VAT that it deducts are both above zero, as in the return.
/// </param>
/// <param name="Entries">The vouchers behind the amount, in the order of the dagbok.</param>
public sealed record VatReportField(VatReturnFieldInfo Info, Money? Amount, IReadOnlyList<VatReportEntry> Entries);

/// <summary>
/// A VAT account compared with the VAT codes of the period's lines. They differ when VAT is booked on the account without
/// a VAT code, for example on the Fri tab, or when a line with a VAT code is on another account.
/// </summary>
/// <param name="AccountNumber">A VAT account in the settings.</param>
/// <param name="ByVatCodes">What the VAT codes put on the account in the period: their debits minus their credits.</param>
/// <param name="OnAccount">What the account got in the period: its debits minus its credits.</param>
/// <param name="Differences">The vouchers that make the difference, each with its part of it, in the order of the dagbok.</param>
public sealed record VatAccountCheck(string AccountNumber, Money ByVatCodes, Money OnAccount, IReadOnlyList<VatReportEntry> Differences)
{
    /// <summary>What the account got beyond what the VAT codes put on it.</summary>
    public Money Difference => OnAccount - ByVatCodes;
}

/// <summary>
/// The VAT report of a period: the fields of the VAT return in MinSkatt, with the amounts that the VAT codes of the
/// period's vouchers give (docs/regler.md, Momskoderna i momsrapporten), and the VAT accounts compared with the codes.
/// The owner types the amounts into MinSkatt; the program sends nothing.
/// </summary>
public sealed class VatReport
{
    /// <param name="ledger">The books of the fiscal year.</param>
    /// <param name="period">The days to report, such as the whole fiscal year.</param>
    /// <param name="accounts">The VAT accounts in the settings.</param>
    /// <param name="rates">The VAT rates, which tell the field of a line from its percentage.</param>
    /// <exception cref="ArgumentException">The period is not within the fiscal year of the books.</exception>
    public VatReport(IReadOnlyLedger ledger, ReportPeriod period, VatAccounts accounts, VatRateTable rates)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(rates);
        var vouchers = new Journal(ledger, period).Vouchers;
        var vatLines = vouchers
            .SelectMany(voucher => voucher.Lines, (voucher, line) => (Voucher: voucher, Line: line))
            .Where(entry => entry.Line.Vat is { Role: not VatLineRole.Base })
            .Select(entry => (entry.Voucher, Field: FieldOf(entry.Line.Vat!, rates), Amount: Declared(entry.Line)))
            .ToList();
        Unplaced = [.. vatLines.Where(line => line.Field is null).Select(line => line.Voucher).Distinct()];

        var placed = vatLines.Where(line => line.Field is not null).ToLookup(line => line.Field!.Value, line => (line.Voucher, line.Amount));
        var fromCodes = VatReturnLayout.Fields
            .Where(info => info.Source == VatFieldSource.VatCodes)
            .ToDictionary(info => info.Field, info => new VatReportField(info, Money.Sum(placed[info.Field].Select(p => p.Amount)), PerVoucher(placed[info.Field])));

        // The taxes in the first parts of the return minus the deductible tax, as MinSkatt works it out.
        var taxToPay = Money.Sum(fromCodes.Values.Select(field => field.Info.Section == VatReturnSection.DeductibleTax ? -field.Amount!.Value : field.Amount!.Value));
        Fields =
        [
            .. VatReturnLayout.Fields.Select(info => info.Source switch
            {
                VatFieldSource.VatCodes => fromCodes[info.Field],
                VatFieldSource.OtherFields => new VatReportField(info, taxToPay, []),
                _ => new VatReportField(info, Amount: null, Entries: []),
            }),
        ];

        AccountChecks = [.. new[] { accounts.InputVatAccount, accounts.OutputVatAccount }.Distinct().Select(account => Check(account, vouchers, accounts))];
    }

    /// <summary>The fields of the return in the order of MinSkatt.</summary>
    public IReadOnlyList<VatReportField> Fields { get; }

    /// <summary>The VAT accounts in the settings, each compared with the VAT codes: the input VAT account first.</summary>
    public IReadOnlyList<VatAccountCheck> AccountChecks { get; }

    /// <summary>
    /// The vouchers with VAT that the report cannot put in any field, for example at a percentage that the rate table
    /// does not know. Their VAT is in no field, so the report is not complete while there are any.
    /// </summary>
    public IReadOnlyList<Voucher> Unplaced { get; }

    /// <summary>The field of a VAT line, or null when the program cannot tell it.</summary>
    /// <remarks>
    /// A company established only on Åland declares the VAT on a service bought from abroad as tax at its rate and the
    /// same VAT as deductible tax (docs/regler.md). A line keeps only its percentage, and the rate table tells its kind.
    /// </remarks>
    private static VatReturnField? FieldOf(VatTag tag, VatRateTable rates) => (tag.Code, tag.Role) switch
    {
        (VatCode.DomesticSale or VatCode.ForeignServicePurchase, VatLineRole.OutputVat) when rates.TryGetKind(tag.Percent, out var kind) =>
            VatReturnLayout.SalesTaxField(kind),
        (VatCode.DomesticPurchase or VatCode.ForeignServicePurchase, VatLineRole.InputVat) => VatReturnField.DeductibleTax,
        _ => null,
    };

    /// <summary>A VAT line's amount as the return has it: VAT owed, a credit in the books, and VAT deducted are both above zero.</summary>
    private static Money Declared(VoucherLine line) => line.Vat!.Role == VatLineRole.OutputVat ? -line.Amount : line.Amount;

    /// <summary>Compares a VAT account with the lines that their VAT codes put on it, according to the settings.</summary>
    private static VatAccountCheck Check(string account, IReadOnlyList<Voucher> vouchers, VatAccounts accounts)
    {
        var lines = vouchers.SelectMany(voucher => voucher.Lines, (voucher, line) => (Voucher: voucher, Line: line)).ToList();
        Money OnAccount(VoucherLine line) => line.AccountNumber == account ? line.Amount : Money.Zero;
        Money ByVatCode(VoucherLine line) => AccountByVatCode(line, accounts) == account ? line.Amount : Money.Zero;

        var differences = PerVoucher(lines.Select(entry => (entry.Voucher, OnAccount(entry.Line) - ByVatCode(entry.Line))))
            .Where(entry => !entry.Amount.IsZero);
        return new VatAccountCheck(
            account,
            Money.Sum(lines.Select(entry => ByVatCode(entry.Line))),
            Money.Sum(lines.Select(entry => OnAccount(entry.Line))),
            [.. differences]);
    }

    /// <summary>The account that a line's VAT code puts it on according to the settings, or null for a line that is no VAT.</summary>
    private static string? AccountByVatCode(VoucherLine line, VatAccounts accounts) => line.Vat?.Role switch
    {
        VatLineRole.InputVat => accounts.InputVatAccount,
        VatLineRole.OutputVat => accounts.OutputVatAccount,
        _ => null,
    };

    /// <summary>Adds up the parts of each voucher, keeping the order of the vouchers.</summary>
    private static IReadOnlyList<VatReportEntry> PerVoucher(IEnumerable<(Voucher Voucher, Money Amount)> parts) =>
        [.. parts.GroupBy(part => part.Voucher, (voucher, own) => new VatReportEntry(voucher, Money.Sum(own.Select(part => part.Amount))))];
}
