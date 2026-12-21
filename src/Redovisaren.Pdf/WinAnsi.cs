using System.Text;

namespace Redovisaren.Pdf;

/// <summary>
/// The characters that the standard fonts can write: WinAnsiEncoding, the PDF name of the Windows code page 1252. It has
/// the letters of the Western European languages, such as å, ä, ö and é, and signs such as € and the dashes. A character
/// outside it, such as Ł or an emoji, cannot be written without embedding a font.
/// </summary>
internal static class WinAnsi
{
    /// <summary>The characters of the codes 128 to 159, where the encoding differs from Latin-1. The other codes have none.</summary>
    private static readonly Dictionary<char, byte> FromCode128 = new()
    {
        ['€'] = 0x80, ['‚'] = 0x82, ['ƒ'] = 0x83, ['„'] = 0x84, ['…'] = 0x85, ['†'] = 0x86, ['‡'] = 0x87, ['ˆ'] = 0x88,
        ['‰'] = 0x89, ['Š'] = 0x8A, ['‹'] = 0x8B, ['Œ'] = 0x8C, ['Ž'] = 0x8E, ['‘'] = 0x91, ['’'] = 0x92, ['“'] = 0x93,
        ['”'] = 0x94, ['•'] = 0x95, ['–'] = 0x96, ['—'] = 0x97, ['˜'] = 0x98, ['™'] = 0x99, ['š'] = 0x9A, ['›'] = 0x9B,
        ['œ'] = 0x9C, ['ž'] = 0x9E, ['Ÿ'] = 0x9F,
    };

    /// <summary>The code of a character, or false when the encoding does not have it.</summary>
    public static bool TryEncode(Rune character, out byte code)
    {
        var value = character.Value;
        if (value is >= ' ' and <= '~' or >= 0xA0 and <= 0xFF)
        {
            code = (byte)value;
            return true;
        }

        return FromCode128.TryGetValue(character.IsBmp ? (char)value : '\0', out code);
    }
}
