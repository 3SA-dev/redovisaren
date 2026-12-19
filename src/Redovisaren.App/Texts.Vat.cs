using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;
using Redovisaren.Core.Vat;

namespace Redovisaren.App;

// VAT codes and rates, and the parts and fields of the VAT report.
public static partial class Texts
{
    /// <summary>
    /// A VAT code with its rate, as a receipt offers it: "Inhemskt köp, 25,5 %".
    /// </summary>
    /// <param name="percent">The rate on the receipt's date, or null when it is not known; then the kind of rate is named.</param>
    public static string VatChoice(VatCode code, VatRateKind kind, decimal? percent)
    {
        var rate = percent is { } known ? Percent(known) : RateKindName(kind);
        return code switch
        {
            VatCode.None => Strings.VatNone,
            VatCode.DomesticPurchase => Format(Strings.VatDomesticPurchase, rate),
            VatCode.DomesticSale => Format(Strings.VatDomesticSale, rate),
            VatCode.ForeignServicePurchase => Format(Strings.VatForeignServicePurchase, rate),
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
    }

    /// <summary>A part of the VAT return, as MinSkatt names it.</summary>
    public static string VatSection(VatReturnSection section) => section switch
    {
        VatReturnSection.DomesticSalesTax => Strings.VatSectionDomesticSalesTax,
        VatReturnSection.PurchaseAndImportTax => Strings.VatSectionPurchaseAndImportTax,
        VatReturnSection.DeductibleTax => Strings.VatSectionDeductibleTax,
        VatReturnSection.TaxToPay => Strings.VatSectionTaxToPay,
        VatReturnSection.SalesPurchasesAndImports => Strings.VatSectionSalesPurchasesAndImports,
        _ => throw new ArgumentOutOfRangeException(nameof(section)),
    };

    /// <summary>
    /// A field of the VAT return, as MinSkatt names it. The tax on domestic sales is named by its rates on the days of
    /// the report, as in "25,5 %", and the tax to pay by whether it is to pay or to get back.
    /// </summary>
    public static string VatField(VatReportField field, ReportPeriod period)
    {
        if (field.Info.RateKind is { } kind)
        {
            var percents = VatRateTable.Finland.PercentsBetween(kind, period.Start, period.End);
            return percents.Count > 0 ? string.Join(Strings.VatRatesJoin, percents.Select(Percent)) : RateKindName(kind);
        }

        return field.Info.Field switch
        {
            VatReturnField.EuGoodsPurchaseTax => Strings.VatFieldEuGoodsPurchaseTax,
            VatReturnField.EuServicePurchaseTax => Strings.VatFieldEuServicePurchaseTax,
            VatReturnField.ImportTax => Strings.VatFieldImportTax,
            VatReturnField.ConstructionPurchaseTax => Strings.VatFieldConstructionPurchaseTax,
            VatReturnField.DeductibleTax => Strings.VatFieldDeductibleTax,
            VatReturnField.TaxToPay => field.Amount?.IsNegative == true ? Strings.VatFieldTaxToGetBack : Strings.VatFieldTaxToPay,
            VatReturnField.ZeroRateSales => Strings.VatFieldZeroRateSales,
            VatReturnField.EuGoodsSales => Strings.VatFieldEuGoodsSales,
            VatReturnField.EuServiceSales => Strings.VatFieldEuServiceSales,
            VatReturnField.EuGoodsPurchases => Strings.VatFieldEuGoodsPurchases,
            VatReturnField.EuServicePurchases => Strings.VatFieldEuServicePurchases,
            VatReturnField.Imports => Strings.VatFieldImports,
            VatReturnField.ConstructionSales => Strings.VatFieldConstructionSales,
            VatReturnField.ConstructionPurchases => Strings.VatFieldConstructionPurchases,
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
    }

    /// <summary>What a field of the VAT report holds, or why the program does not fill it in.</summary>
    public static string VatFieldExplanation(VatReportField field) => field.Info.Source switch
    {
        VatFieldSource.VatCodes when field.Entries.Count == 0 => string.Join(' ', VatCodesIn(field.Info), Strings.VatNoEntries),
        VatFieldSource.VatCodes => VatCodesIn(field.Info),
        VatFieldSource.OtherFields => Strings.VatTaxToPayExplanation,
        VatFieldSource.NotForAland => Strings.VatNotForAlandExplanation,
        VatFieldSource.NotSupported => Strings.VatNotSupportedExplanation,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Whether a VAT account agrees with the VAT codes, and if not, why.</summary>
    public static string VatAccountCheck(VatAccountCheck check)
    {
        if (check.Agrees)
        {
            return Strings.VatAccountAgrees;
        }

        string?[] sentences =
        [
            check.Difference.IsZero
                ? Format(Strings.VatAccountChangedAsVatCodes, Euros(check.OnAccount))
                : Format(Strings.VatAccountDiffers, Euros(check.OnAccount), Euros(check.ByVatCodes), Euros(check.Difference)),
            NumberSentence(Strings.VatAccountCorrectedVouchers, check.PairedInThePeriod.Select(entry => entry.Voucher.Number)),
            NumberSentence(Strings.VatAccountPairedOutsideThePeriod, check.PairedOutsideThePeriod.Select(entry => entry.Voucher.Number)),
            check.LeftToCheck.Count > 0 ? Strings.VatAccountDifferenceAdvice : null,
        ];
        return string.Join(' ', sentences.OfType<string>());
    }

    /// <summary>Which vouchers have VAT that the VAT report cannot put in any field, or null when there are none.</summary>
    public static string? VatUnplaced(IReadOnlyList<Voucher> vouchers) =>
        NumberSentence(Strings.VatUnplacedNote, vouchers.Select(voucher => voucher.Number));

    /// <summary>A VAT rate: "25,5 %".</summary>
    private static string Percent(decimal percent) => Format(Strings.Percent, NumberText.Format(percent, "0.##"));

    /// <summary>Which VAT a field that the VAT codes fill in holds.</summary>
    private static string VatCodesIn(VatReturnFieldInfo field) => field switch
    {
        { RateKind: not null } => Strings.VatSalesTaxExplanation,
        { Field: VatReturnField.DeductibleTax } => Strings.VatDeductibleTaxExplanation,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    private static string RateKindName(VatRateKind kind) => kind switch
    {
        VatRateKind.General => Strings.VatRateGeneral,
        VatRateKind.Reduced => Strings.VatRateReduced,
        VatRateKind.Lowest => Strings.VatRateLowest,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
