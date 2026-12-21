namespace Redovisaren.Core.Vat;

/// <summary>The VAT of an amount at a percentage, rounded to cents. VAT is computed only here.</summary>
internal static class VatAmounts
{
    /// <summary>VAT included in a gross amount: gross × p / (100 + p), rounded to cents.</summary>
    public static Money IncludedIn(Money gross, decimal percent) =>
        Rounding.ToCents(gross.ToEuros() * percent / (100m + percent));

    /// <summary>VAT on top of a net amount: net × p / 100, rounded to cents.</summary>
    public static Money OnTopOf(Money net, decimal percent) =>
        Rounding.ToCents(net.ToEuros() * percent / 100m);
}
