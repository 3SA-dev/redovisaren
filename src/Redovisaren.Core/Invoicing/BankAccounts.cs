namespace Redovisaren.Core.Invoicing;

/// <summary>
/// The bank details on an invoice: the IBAN that the customer pays to and the bank's BIC. They are checked as their
/// standards define them, so that a typing error is found before an invoice goes out: an IBAN by its check digits
/// (ISO 13616), and a BIC by its form (ISO 9362).
/// </summary>
public static class BankAccounts
{
    /// <summary>The length of the groups that <see cref="FormatIban"/> writes, as on bank statements.</summary>
    private const int GroupLength = 4;

    /// <summary>An IBAN or a BIC as the program stores it: without spaces, in capitals.</summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Concat(text.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
    }

    /// <summary>
    /// Whether a text, as <see cref="Normalize"/> writes it, is an IBAN: two letters for the country, two check digits
    /// and letters and digits, 15 to 34 characters in all, with check digits that are right. They are right when the
    /// IBAN, with its first four characters moved last and each letter written as a number from 10 for A to 35 for Z,
    /// leaves 1 when divided by 97.
    /// </summary>
    public static bool IsIban(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length is < 15 or > 34
            || !char.IsAsciiLetterUpper(text[0]) || !char.IsAsciiLetterUpper(text[1])
            || !char.IsAsciiDigit(text[2]) || !char.IsAsciiDigit(text[3])
            || !text.All(IsDigitOrCapital))
        {
            return false;
        }

        var remainder = 0;
        foreach (var c in text[4..] + text[..4])
        {
            remainder = char.IsAsciiDigit(c)
                ? ((remainder * 10) + (c - '0')) % 97
                : ((remainder * 100) + (c - 'A' + 10)) % 97;
        }

        return remainder == 1;
    }

    /// <summary>
    /// Whether a text, as <see cref="Normalize"/> writes it, has the form of a BIC: four letters or digits for the bank,
    /// two letters for the country, two letters or digits for the place, and maybe three letters or digits for the
    /// branch, such as HELSFIHH.
    /// </summary>
    public static bool IsBic(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length is 8 or 11
            && text.All(IsDigitOrCapital)
            && char.IsAsciiLetterUpper(text[4]) && char.IsAsciiLetterUpper(text[5]);
    }

    /// <summary>An IBAN in groups of four, as people read it: "FI21 1234 5600 0007 85".</summary>
    public static string FormatIban(string iban)
    {
        ArgumentNullException.ThrowIfNull(iban);
        return string.Join(' ', iban.Chunk(GroupLength).Select(group => new string(group)));
    }

    private static bool IsDigitOrCapital(char c) => char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c);
}
