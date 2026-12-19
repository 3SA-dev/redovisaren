using Redovisaren.Core.Entries;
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

    /// <summary>The choices that a receipt offers, in the order of <see cref="EntryVat.Supported"/>.</summary>
    public static IReadOnlyList<VatChoice> All() => [.. EntryVat.Supported.Select(vat => new VatChoice(vat.Code, vat.Kind))];

    /// <summary>The text, which a screen reader says for the choice, since it says what an item's text is.</summary>
    public override string ToString() => Text;

    /// <summary>Shows the rate on a date. Without a date, or without a rate on it, the kind of rate is named instead.</summary>
    public void ShowRateOn(DateOnly? date) =>
        Text = Texts.VatChoice(Code, Kind, date is { } day && VatRateTable.Finland.TryGetPercent(Kind, day, out var percent) ? percent : null);
}
