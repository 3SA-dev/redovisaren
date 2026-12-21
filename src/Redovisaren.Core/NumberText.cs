using System.Globalization;
using System.Text;

namespace Redovisaren.Core;

/// <summary>
/// Numbers as the program shows them, the Finnish-Swedish way (CLAUDE.md rule 26): a decimal comma, and a no-break
/// space between thousands so that an amount never wraps. The format is fixed, so it does not depend on the
/// computer's settings.
/// </summary>
public static class NumberText
{
    /// <summary>
    /// The largest number <see cref="TryParse"/> reads, either way: 999 999 999 999,99. It is far more than any amount
    /// in the books, and small enough that tens of thousands of such amounts add up without overflow, so that a sum of
    /// typed amounts never fails.
    /// </summary>
    public const decimal MaxTyped = 999_999_999_999.99m;

    private static readonly NumberFormatInfo FinnishSwedish = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = "\u00A0",
    };

    /// <summary>Writes a number with a .NET format string, such as "N2" for 1 234,56.</summary>
    public static string Format(decimal number, string format) => number.ToString(format, FinnishSwedish);

    /// <summary>Writes a number with only the decimals it has, at most two, such as 25,5 for a VAT rate or 1,5 for hours.</summary>
    public static string Compact(decimal number) => Format(number, "0.##");

    /// <summary>
    /// Reads a number typed by a person, such as "1 234,56", "1234.5" or "-12". Returns false for anything that is not
    /// a number with at most two decimals, and for a number larger than <see cref="MaxTyped"/> either way.
    /// </summary>
    public static bool TryParse(string? text, out decimal number)
    {
        number = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = new StringBuilder(text.Length);
        foreach (var c in text.Trim())
        {
            // Spaces of any kind are thousands separators. The minus sign, which text copied from a document can have,
            // counts as a hyphen-minus.
            if (char.IsWhiteSpace(c))
            {
                continue;
            }

            cleaned.Append(c == '\u2212' ? '-' : c);
        }

        var s = cleaned.ToString();
        var negative = s.StartsWith('-');
        if (negative)
        {
            s = s[1..];
        }

        var separator = s.IndexOfAny([',', '.']);
        var wholePart = separator < 0 ? s : s[..separator];
        var fractionPart = separator < 0 ? string.Empty : s[(separator + 1)..];

        if (wholePart.Length == 0 || fractionPart.Length > 2
            || (separator >= 0 && fractionPart.Length == 0)
            || !wholePart.All(char.IsAsciiDigit) || !fractionPart.All(char.IsAsciiDigit))
        {
            return false;
        }

        try
        {
            var whole = long.Parse(wholePart, NumberStyles.None, CultureInfo.InvariantCulture);
            var fraction = fractionPart.Length == 0
                ? 0
                : long.Parse(fractionPart.PadRight(2, '0'), NumberStyles.None, CultureInfo.InvariantCulture);
            var hundredths = checked((whole * 100) + fraction);
            if (hundredths > MaxTyped * 100m)
            {
                return false;
            }

            number = (negative ? -hundredths : hundredths) / 100m;
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
