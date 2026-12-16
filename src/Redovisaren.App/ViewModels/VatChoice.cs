using Redovisaren.Core.Vat;

namespace Redovisaren.App.ViewModels;

/// <summary>A VAT code and rate to choose for a receipt. Its text shows the rate on the receipt's date.</summary>
public sealed class VatChoice(VatCode code, VatRateKind kind) : ObservableObject
{
    public VatCode Code { get; } = code;

    /// <summary>The kind of rate. It does not matter for <see cref="VatCode.None"/>.</summary>
    public VatRateKind Kind { get; } = kind;

    /// <summary>What the list shows, such as "Inhemskt köp, 25,5 %".</summary>
    public string Text
    {
        get;
        private set => SetProperty(ref field, value);
    } = "";

    /// <summary>
    /// The choices in the order a receipt offers them: purchases first, since most receipts are costs. Only the
    /// cases that the program supports are offered (see <see cref="VatCode"/> and docs/regler.md).
    /// </summary>
    public static IReadOnlyList<VatChoice> All() =>
    [
        new(VatCode.DomesticPurchase, VatRateKind.General),
        new(VatCode.DomesticPurchase, VatRateKind.Reduced),
        new(VatCode.DomesticPurchase, VatRateKind.Lowest),
        new(VatCode.ForeignServicePurchase, VatRateKind.General),
        new(VatCode.None, VatRateKind.General),
        new(VatCode.DomesticSale, VatRateKind.General),
    ];

    /// <summary>Shows the rate on a date. Without a date, or without a rate on it, the kind of rate is named instead.</summary>
    public void ShowRateOn(DateOnly? date) =>
        Text = Texts.VatChoice(Code, Kind, date is { } day && VatRateTable.Finland.TryGetPercent(Kind, day, out var percent) ? percent : null);
}
