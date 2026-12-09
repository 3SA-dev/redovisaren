using Redovisaren.Core.Vat;

namespace Redovisaren.Core.Tests;

public class VatRateTableTests
{
    [Theory]
    [InlineData(2024, 8, 31, 24)]
    [InlineData(2024, 9, 1, 25.5)]
    [InlineData(2026, 12, 9, 25.5)]
    public void GeneralRateFollowsTheDateOfTheEntry(int year, int month, int day, double expected)
    {
        Assert.True(VatRateTable.Finland.TryGetPercent(VatRateKind.General, new DateOnly(year, month, day), out var percent));
        Assert.Equal((decimal)expected, percent);
    }

    [Theory]
    [InlineData(2025, 12, 31, 14)]
    [InlineData(2026, 1, 1, 13.5)]
    public void ReducedRateFollowsTheDateOfTheEntry(int year, int month, int day, double expected)
    {
        Assert.True(VatRateTable.Finland.TryGetPercent(VatRateKind.Reduced, new DateOnly(year, month, day), out var percent));
        Assert.Equal((decimal)expected, percent);
    }

    [Fact]
    public void HasNoRateForDatesBeforeTheTable()
    {
        Assert.False(VatRateTable.Finland.TryGetPercent(VatRateKind.General, new DateOnly(2023, 12, 31), out _));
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
