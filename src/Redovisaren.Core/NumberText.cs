using System.Globalization;

namespace Redovisaren.Core;

/// <summary>
/// Numbers as the program shows them, the Finnish-Swedish way (CLAUDE.md rule 26): a decimal comma, and a no-break
/// space between thousands so that an amount never wraps. The format is fixed, so it does not depend on the
/// computer's settings.
/// </summary>
public static class NumberText
{
    private static readonly NumberFormatInfo FinnishSwedish = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = "\u00A0",
    };

    /// <summary>Writes a number with a .NET format string, such as "N2" for 1 234,56 or "0.##" for 25,5.</summary>
    public static string Format(decimal number, string format) => number.ToString(format, FinnishSwedish);
}
