using System.Globalization;

namespace Redovisaren.Core;

/// <summary>
/// Dates as the program shows them and people type them, the Finnish-Swedish way: 10.12.2026
/// (CLAUDE.md rule 26). The format is fixed, so it does not depend on the computer's settings.
/// </summary>
public static class DateText
{
    private const string Pattern = "d.M.yyyy";

    /// <summary>Writes a date without leading zeros: "1.1.2026".</summary>
    public static string Format(DateOnly date) => date.ToString(Pattern, CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads a date typed as day, month and a four-digit year, such as "1.1.2026" or "01.01.2026".
    /// Returns false for anything else, including a date that does not exist.
    /// </summary>
    public static bool TryParse(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text?.Trim(), Pattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>
    /// Reads the first and the last day of a period, each as <see cref="TryParse"/> reads a date. Returns false unless
    /// both are dates. Whether the period itself makes sense is for the caller to check.
    /// </summary>
    public static bool TryParsePeriod(string? startText, string? endText, out DateOnly start, out DateOnly end)
    {
        end = default;
        return TryParse(startText, out start) && TryParse(endText, out end);
    }
}
