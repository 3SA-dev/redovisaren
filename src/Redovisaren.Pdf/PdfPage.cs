using System.Globalization;
using System.Text;

namespace Redovisaren.Pdf;

/// <summary>
/// One A4 page of text and lines, written as a PDF 1.4 file. The text uses the standard fonts (see <see cref="PdfFont"/>)
/// with WinAnsiEncoding, so no font is embedded and the file is small. Positions are in points, 1/72 of an inch, from the
/// lower left corner of the page. A character that the fonts do not have is left out: the page tells which was the
/// first (see <see cref="MissingCharacter"/>), and is then not written as a file.
/// </summary>
internal sealed class PdfPage
{
    /// <summary>The width of an A4 page in points: 210 mm.</summary>
    public const double Width = 595.28;

    /// <summary>The height of an A4 page in points: 297 mm.</summary>
    public const double Height = 841.89;

    private readonly StringBuilder _content = new();

    /// <summary>The first character of the text on the page that the fonts do not have, or null when they have every one.</summary>
    public Rune? MissingCharacter { get; private set; }

    /// <summary>Writes a line of text with its baseline starting at a point.</summary>
    public void Text(double x, double y, PdfFont font, double size, string text)
    {
        _content.Append(CultureInfo.InvariantCulture, $"BT /{FontName(font)} {Number(size)} Tf {Number(x)} {Number(y)} Td (");
        foreach (var character in text.EnumerateRunes())
        {
            if (WinAnsi.TryEncode(character, out var code))
            {
                AppendEscaped(code);
            }
            else
            {
                MissingCharacter ??= character;
            }
        }

        _content.Append(") Tj ET\n");
    }

    /// <summary>Writes a line of text that ends at <paramref name="right"/>, as the numbers of a column do.</summary>
    public void TextEndingAt(double right, double y, PdfFont font, double size, string text) =>
        Text(right - TextWidth(font, size, text), y, font, size, text);

    /// <summary>Draws a straight line, <paramref name="thickness"/> points thick.</summary>
    public void Line(double x1, double y1, double x2, double y2, double thickness) => _content.Append(
        CultureInfo.InvariantCulture,
        $"{Number(thickness)} w {Number(x1)} {Number(y1)} m {Number(x2)} {Number(y2)} l S\n");

    /// <summary>How wide a line of text is in a font and a size, in points, without the characters that the fonts do not have.</summary>
    public static double TextWidth(PdfFont font, double size, string text)
    {
        var thousandths = 0;
        foreach (var character in text.EnumerateRunes())
        {
            if (WinAnsi.TryEncode(character, out var code))
            {
                thousandths += FontMetrics.Width(font, code);
            }
        }

        return thousandths * size / 1000;
    }

    /// <summary>
    /// Splits a text into lines that are at most <paramref name="width"/> wide: at its own line breaks, and between words.
    /// A word that is wider is split where it must be. Empty lines are left out.
    /// </summary>
    public static IReadOnlyList<string> Wrap(string text, PdfFont font, double size, double width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = string.Empty;
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var longer = line.Length == 0 ? word : $"{line} {word}";
                if (TextWidth(font, size, longer) <= width)
                {
                    line = longer;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                }

                line = word;
                while (TextWidth(font, size, line) > width)
                {
                    var fitting = FittingLength(line, font, size, width);
                    lines.Add(line[..fitting]);
                    line = line[fitting..];
                }
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    /// <summary>The page as a PDF file: numbered objects for the page, its fonts and its content, and a table of where each starts.</summary>
    /// <exception cref="InvalidOperationException">
    /// A text has a character that the fonts do not have, which the file would leave out (see <see cref="MissingCharacter"/>).
    /// </exception>
    public byte[] ToPdf()
    {
        if (MissingCharacter is { } missing)
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"The page has a character that the fonts do not have: U+{missing.Value:X4}."));
        }

        var content = _content.ToString();
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Number(Width)} {Number(Height)}] " +
                "/Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
        ];

        // Everything written is ASCII, since the text has its other characters as escapes, so a character is a byte.
        var file = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var table = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            file.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        file.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{table}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(file.ToString());
    }

    /// <summary>The length of the longest start of a word that fits a width, at least one character so that a split always ends.</summary>
    private static int FittingLength(string word, PdfFont font, double size, double width)
    {
        var length = 1;
        while (length < word.Length && TextWidth(font, size, word[..(length + 1)]) <= width)
        {
            length++;
        }

        return length;
    }

    /// <summary>A character of a text string, with the characters that end or escape a string escaped, and the codes from 128 as octal escapes.</summary>
    private void AppendEscaped(byte code)
    {
        if (code is (byte)'(' or (byte)')' or (byte)'\\')
        {
            _content.Append('\\').Append((char)code);
        }
        else if (code < 128)
        {
            _content.Append((char)code);
        }
        else
        {
            _content.Append('\\').Append(Convert.ToString(code, 8));
        }
    }

    private static string FontName(PdfFont font) => font == PdfFont.Bold ? "F2" : "F1";

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
