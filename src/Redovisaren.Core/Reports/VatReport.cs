using Redovisaren.Core.Accounting;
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
public sealed record VatReportField(VatReturnFieldInfo Info, Money? Amount, IReadOnlyList<VatReportEntry> Entries)
{
    /// <summary>
    /// For a field of the tax at a kind of rate, the percentages of that kind on the days of the report, oldest first, so
    /// that a report across a change of rate has both. Empty for the other fields.
    /// </summary>
    public IReadOnlyList<decimal> Percents { get; init; } = [];
}

/// <summary>
/// A VAT account compared with the VAT codes of the period's lines. They differ when VAT is booked on the account without
/// a VAT code, for example on the Fri tab, or when a line with a VAT code is on another account.
/// </summary>
/// <param name="AccountNumber">A VAT account in the settings.</param>
/// <param name="ByVatCodes">What the VAT codes put on the account in the period: their debits minus their credits.</param>
/// <param name="OnAccount">What the account got in the period: its debits minus its credits.</param>
/// <param name="Differences">The vouchers that make the difference, each with its part of it, in the order of the dagbok.</param>
/// <param name="LeftToCheck">
/// The differences of the vouchers without a counterpart in the books (<see cref="IReadOnlyLedger.CounterpartOf"/>), which
/// the owner should check. Together with <see cref="PairedOutsideThePeriod"/> they add up to <see cref="Difference"/>.
/// </param>
/// <param name="PairedOutsideThePeriod">The differences of the vouchers whose counterpart is outside the period.</param>
public sealed record VatAccountCheck(
    string AccountNumber,
    Money ByVatCodes,
    Money OnAccount,
    IReadOnlyList<VatReportEntry> Differences,
    IReadOnlyList<VatReportEntry> LeftToCheck,
    IReadOnlyList<VatReportEntry> PairedOutsideThePeriod)
{
    /// <summary>What the account got beyond what the VAT codes put on it.</summary>
    public Money Difference => OnAccount - ByVatCodes;

    /// <summary>
    /// Whether the account and the VAT codes agree on every voucher. Differences that cancel out, such as VAT without a
    /// VAT code and its correction, still make them differ, so that the vouchers are shown.
    /// </summary>
    public bool Agrees => Differences.Count == 0;

    /// <summary>
    /// The differences of the vouchers whose counterpart is in the period too, so that they cancel out: all but those
    /// <see cref="LeftToCheck"/> and <see cref="PairedOutsideThePeriod"/>.
    /// </summary>
    public IReadOnlyList<VatReportEntry> PairedInThePeriod => [.. Differences.Except(LeftToCheck).Except(PairedOutsideThePeriod)];

    /// <summary>
    /// Whether the owner should look at the differences: some are left to check or paired outside the period. Differences
    /// paired in the period need nothing.
    /// </summary>
    public bool NeedsAttention => LeftToCheck.Count > 0 || PairedOutsideThePeriod.Count > 0;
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
        var lines = new Journal(ledger, period).Lines;
        var vatLines = lines
            .Where(entry => entry.Line.Vat is { Role: not VatLineRole.Base })
            .Select(entry => (entry.Voucher, Field: FieldOf(entry.Line, rates), Amount: Declared(entry.Line)))
            .ToList();
        Unplaced = [.. vatLines.Where(line => line.Field is null).Select(line => line.Voucher).Distinct()];

        // A voucher's VAT is placed whole or not at all, so that the deduction of the VAT on a service bought from
        // abroad is never counted while its tax is left out.
        var placed = vatLines.Where(line => !Unplaced.Contains(line.Voucher)).ToList();
        var byField = placed.ToLookup(line => line.Field, line => (line.Voucher, line.Amount));

        // The taxes in the first parts of the return minus the deductible tax, as MinSkatt works it out.
        var taxToPay = Money.Sum(placed.Select(line => line.Field == VatReturnField.DeductibleTax ? -line.Amount : line.Amount));
        Fields =
        [
            .. VatReturnLayout.Fields.Select(info => (info.Source switch
            {
                VatFieldSource.VatCodes => FromCodes(info, byField[info.Field]),
                VatFieldSource.OtherFields => new VatReportField(info, taxToPay, []),
                _ => new VatReportField(info, Amount: null, Entries: []),
            }) with { Percents = info.RateKind is { } kind ? rates.PercentsBetween(kind, period.Start, period.End) : [] }),
        ];

        AccountChecks = [.. new[] { accounts.InputVatAccount, accounts.OutputVatAccount }.Distinct().Select(account => Check(account, lines, accounts, ledger, period))];
        IsWholeTaxPeriod = period.Start == new DateOnly(period.Start.Year, 1, 1) && period.End == new DateOnly(period.Start.Year, 12, 31);
    }

    /// <summary>The fields of the return in the order of MinSkatt.</summary>
    public IReadOnlyList<VatReportField> Fields { get; }

    /// <summary>The VAT accounts in the settings, each compared with the VAT codes: the input VAT account first.</summary>
    public IReadOnlyList<VatAccountCheck> AccountChecks { get; }

    /// <summary>
    /// The vouchers with VAT that the report cannot put in any field, for example at a percentage that the rate table
    /// does not know. None of their VAT is in any field, not even VAT that the report could place, so the report is not
    /// complete while there are any.
    /// </summary>
    public IReadOnlyList<Voucher> Unplaced { get; }

    /// <summary>
    /// Whether the days of the report are one whole calendar year, the company's tax period for VAT (docs/regler.md,
    /// Skatteperiod kalenderår). Otherwise the amounts are not the ones to declare for a tax period.
    /// </summary>
    public bool IsWholeTaxPeriod { get; }

    /// <summary>The field of a VAT line, or null when the program cannot tell it.</summary>
    /// <remarks>
    /// A company established only on Åland declares the VAT on a service bought from abroad as tax at its rate and the
    /// same VAT as deductible tax (docs/regler.md). A line keeps only its percentage, and the rate table tells its kind.
    /// </remarks>
    private static VatReturnField? FieldOf(VoucherLine line, VatRateTable rates) => line.Vat switch
    {
        { Code: VatCode.DomesticSale or VatCode.ForeignServicePurchase, Role: VatLineRole.OutputVat } vat when rates.TryGetKind(vat.Percent, out var kind) =>
            VatReturnLayout.SalesTaxField(kind),
        { Code: VatCode.DomesticPurchase or VatCode.ForeignServicePurchase, Role: VatLineRole.InputVat } => VatReturnField.DeductibleTax,
        _ => null,
    };

    /// <summary>A VAT line's amount as the return has it: VAT owed, a credit in the books, and VAT deducted are both above zero.</summary>
    private static Money Declared(VoucherLine line) => line.Vat?.Role == VatLineRole.OutputVat ? -line.Amount : line.Amount;

    /// <summary>A field that the VAT codes fill in, from the declared amounts of its lines.</summary>
    private static VatReportField FromCodes(VatReturnFieldInfo info, IEnumerable<(Voucher Voucher, Money Amount)> parts)
    {
        var entries = PerVoucher(parts);
        return new VatReportField(info, Money.Sum(entries.Select(entry => entry.Amount)), entries);
    }

    /// <summary>Compares a VAT account with the lines that their VAT codes put on it, according to the settings.</summary>
    private static VatAccountCheck Check(
        string account, IReadOnlyList<(Voucher Voucher, VoucherLine Line)> lines, VatAccounts accounts, IReadOnlyLedger ledger, ReportPeriod period)
    {
        Money OnAccount(VoucherLine line) => line.AccountNumber == account ? line.Amount : Money.Zero;
        Money ByVatCode(VoucherLine line) =>
            line.Vat is { Role: not VatLineRole.Base } vat && accounts.AccountFor(vat.Role) == account ? line.Amount : Money.Zero;
        Voucher? CounterpartOf(VatReportEntry entry) => ledger.CounterpartOf(entry.Voucher.Number);

        IReadOnlyList<VatReportEntry> differences =
            [.. PerVoucher(lines.Select(entry => (entry.Voucher, OnAccount(entry.Line) - ByVatCode(entry.Line)))).Where(entry => !entry.Amount.IsZero)];
        return new VatAccountCheck(
            account,
            Money.Sum(lines.Select(entry => ByVatCode(entry.Line))),
            Money.Sum(lines.Select(entry => OnAccount(entry.Line))),
            differences,
            [.. differences.Where(entry => CounterpartOf(entry) is null)],
            [.. differences.Where(entry => CounterpartOf(entry) is { } counterpart && !period.Contains(counterpart.Date))]);
    }

    /// <summary>Adds up the parts of each voucher, keeping the order of the vouchers.</summary>
    private static IReadOnlyList<VatReportEntry> PerVoucher(IEnumerable<(Voucher Voucher, Money Amount)> parts) =>
        [.. parts.GroupBy(part => part.Voucher, (voucher, own) => new VatReportEntry(voucher, Money.Sum(own.Select(part => part.Amount))))];
}
