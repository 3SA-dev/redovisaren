using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Tests;

public class VatRateTableTests
{
    /// <summary>The days on both sides of the two changes of rate, and a day long after the change.</summary>
    public static TheoryData<VatRateKind, DateOnly, decimal> RatesOnDays() => new()
    {
        { VatRateKind.General, new(2024, 8, 31), 24m },
        { VatRateKind.General, new(2024, 9, 1), 25.5m },
        { VatRateKind.General, new(2026, 12, 9), 25.5m },
        { VatRateKind.Reduced, new(2025, 12, 31), 14m },
        { VatRateKind.Reduced, new(2026, 1, 1), 13.5m },
    };

    [Theory]
    [MemberData(nameof(RatesOnDays))]
    public void TheRateFollowsTheDateOfTheEntry(VatRateKind kind, DateOnly day, decimal expected)
    {
        Assert.True(VatRateTable.Finland.TryGetPercent(kind, day, out var percent));
        Assert.Equal(expected, percent);
    }

    [Fact]
    public void HasNoRateForDatesBeforeTheTable()
    {
        Assert.False(VatRateTable.Finland.TryGetPercent(VatRateKind.General, new DateOnly(2023, 12, 31), out _));
    }

    /// <summary>Every percentage that a rate in the table has had, old and current.</summary>
    public static TheoryData<decimal, VatRateKind> KindsOfPercentages() => new()
    {
        { 24m, VatRateKind.General },
        { 25.5m, VatRateKind.General },
        { 14m, VatRateKind.Reduced },
        { 13.5m, VatRateKind.Reduced },
        { 10m, VatRateKind.Lowest },
    };

    [Theory]
    [MemberData(nameof(KindsOfPercentages))]
    public void TheKindOfARateIsFoundFromItsPercentageAlsoAfterTheRateHasChanged(decimal percent, VatRateKind expected)
    {
        Assert.True(VatRateTable.Finland.TryGetKind(percent, out var kind));
        Assert.Equal(expected, kind);
    }

    [Fact]
    public void NoKindIsFoundForAPercentageThatNoRateHasHad()
    {
        Assert.False(VatRateTable.Finland.TryGetKind(12m, out _));
    }

    [Fact]
    public void RefusesTwoKindsOfRateWithTheSamePercentage()
    {
        // A booked line keeps only its percentage, so the VAT report could not tell which field its VAT belongs in.
        Assert.Throws<ArgumentException>(() => new VatRateTable(
        [
            new VatRate(VatRateKind.Reduced, 10m, new(2020, 1, 1), new(2020, 12, 31)),
            new VatRate(VatRateKind.Lowest, 10m, new(2021, 1, 1), null),
        ]));
    }

    [Fact]
    public void ThePercentagesOfAPeriodAreTheOnesThatApplyOnSomeDayOfIt()
    {
        Assert.Equal([24m, 25.5m], VatRateTable.Finland.PercentsBetween(VatRateKind.General, new(2024, 1, 1), new(2024, 12, 31)));
        Assert.Equal([13.5m], VatRateTable.Finland.PercentsBetween(VatRateKind.Reduced, new(2026, 1, 1), new(2026, 12, 31)));
        Assert.Equal([14m], VatRateTable.Finland.PercentsBetween(VatRateKind.Reduced, new(2025, 12, 31), new(2025, 12, 31)));
    }

    [Fact]
    public void RefusesOverlappingRatesOfTheSameKind()
    {
        Assert.Throws<ArgumentException>(() => new VatRateTable(
        [
            new VatRate(VatRateKind.General, 24m, new(2024, 1, 1), new(2024, 9, 1)),
            new VatRate(VatRateKind.General, 25.5m, new(2024, 9, 1), null),
        ]));
    }
}
