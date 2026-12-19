using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Tests;

public class VatRateTableTests
{
    [Theory]
    [InlineData(VatRateKind.General, 2024, 8, 31, 24)]
    [InlineData(VatRateKind.General, 2024, 9, 1, 25.5)]
    [InlineData(VatRateKind.General, 2026, 12, 9, 25.5)]
    [InlineData(VatRateKind.Reduced, 2025, 12, 31, 14)]
    [InlineData(VatRateKind.Reduced, 2026, 1, 1, 13.5)]
    public void TheRateFollowsTheDateOfTheEntry(VatRateKind kind, int year, int month, int day, double expected)
    {
        Assert.True(VatRateTable.Finland.TryGetPercent(kind, new DateOnly(year, month, day), out var percent));
        Assert.Equal((decimal)expected, percent);
    }

    [Fact]
    public void HasNoRateForDatesBeforeTheTable()
    {
        Assert.False(VatRateTable.Finland.TryGetPercent(VatRateKind.General, new DateOnly(2023, 12, 31), out _));
    }

    [Theory]
    [InlineData(24, VatRateKind.General)]
    [InlineData(25.5, VatRateKind.General)]
    [InlineData(14, VatRateKind.Reduced)]
    [InlineData(13.5, VatRateKind.Reduced)]
    [InlineData(10, VatRateKind.Lowest)]
    public void TheKindOfARateIsFoundFromItsPercentageAlsoAfterTheRateHasChanged(double percent, VatRateKind expected)
    {
        Assert.True(VatRateTable.Finland.TryGetKind((decimal)percent, out var kind));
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
