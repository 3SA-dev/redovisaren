namespace Redovisaren.Core;

/// <summary>
/// The only place where amounts are rounded (CLAUDE.md rule 6).
/// </summary>
/// <remarks>
/// Rule: round to the nearest cent, and a half cent away from zero (0,005 becomes 0,01 and
/// -0,005 becomes -0,01). This is ordinary commercial rounding, applied to the tax amount of
/// each entry.
/// </remarks>
internal static class Rounding
{
    public static Money ToCents(decimal euros) =>
        new(decimal.ToInt64(decimal.Round(euros * 100m, 0, MidpointRounding.AwayFromZero)));
}
