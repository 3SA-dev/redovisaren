using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Redovisaren.Core.Invoicing;
using static Redovisaren.Tests.Booking;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Pdf.Tests;

public class InvoicePdfTests
{
    /// <summary>The words on the invoices, as the program gives them.</summary>
    private static readonly InvoicePdfTexts Words = new()
    {
        Title = "Faktura",
        Preview = "Förhandsgranskning",
        Number = "Fakturanummer",
        InvoiceDate = "Fakturadatum",
        DeliveryDate = "Leveransdag",
        DueDate = "Förfallodag",
        PaymentTerm = "Betalningsvillkor",
        PaymentTermDays = "{0} dagar netto",
        BusinessId = "FO-nummer {0}",
        Customer = "Kund",
        Note = "Tilläggsinformation",
        Description = "Beskrivning",
        Quantity = "Antal",
        UnitPrice = "À-pris exkl. moms",
        VatRate = "Moms",
        Amount = "Summa",
        TaxBase = "Summa exkl. moms",
        Vat = "Moms {0}",
        Total = "Att betala",
        PaymentDetails = "Betalningsuppgifter",
        Recipient = "Mottagare",
        Iban = "IBAN",
        Bic = "BIC",
        Message = "Meddelande",
        Euros = "{0} €",
        Percent = "{0} %",
    };

    /// <summary>Windows code page 1252, which WinAnsiEncoding is, to read the text of a page independently of the program.</summary>
    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    [Fact]
    public void WritesAPdfWhoseTableTellsWhereEachObjectStarts()
    {
        var file = Encoding.ASCII.GetString(Written(InvoiceDraft(), number: 12));

        Assert.StartsWith("%PDF-1.4\n", file, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF\n", file, StringComparison.Ordinal);
        var table = Number(file, @"startxref\n(\d+)\n");
        Assert.StartsWith("xref\n0 7\n", file[table..], StringComparison.Ordinal);
        var offsets = Regex.Matches(file[table..], @"(\d{10}) 00000 n ").Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(6, offsets.Count);
        for (var i = 0; i < offsets.Count; i++)
        {
            Assert.StartsWith($"{i + 1} 0 obj\n", file[offsets[i]..], StringComparison.Ordinal);
        }

        var start = file.IndexOf("stream\n", StringComparison.Ordinal) + "stream\n".Length;
        Assert.Equal("\nendstream", file.Substring(start + Number(file, @"/Length (\d+)"), "\nendstream".Length));
    }

    [Fact]
    public void ShowsEverythingTheLawAsksOfAnInvoice()
    {
        var texts = TextsOf(Written(InvoiceDraft(Row(175.00m)), number: 12));

        string[] expected =
        [
            // The seller, the number and the dates.
            "Exempelbolaget Ab", "Exempelvägen 1", "22100 Mariehamn", "FO-nummer 1234567-8",
            "Fakturanummer", "12", "Fakturadatum", "21.12.2026", "Leveransdag", "18.12.2026",

            // The customer, and what was sold: how many, the price of one without VAT, the rate and the amount.
            "Kunden Ab", "Kundgatan 2", "00100 Helsingfors",
            "IT-support", "1", "139,44 €", "25,5 %", "175,00 €",

            // The tax base, the VAT, and what the customer needs to pay.
            "Summa exkl. moms", "Moms 25,5 %", "35,56 €", "Att betala",
            "Förfallodag", "4.1.2027", "FI21 1234 5600 0007 85", "EXMPFIHH",
        ];
        Assert.All(expected, text => Assert.Contains(text, texts));
    }

    /// <summary>The number is both a fact at the top and the message that the customer pays with.</summary>
    [Theory]
    [InlineData(12, "12")]
    [InlineData(null, "Förhandsgranskning")]
    public void ShowsTheNumberOrThatTheInvoiceIsAPreview(int? number, string shown)
    {
        var texts = TextsOf(Written(InvoiceDraft(), number));

        Assert.Equal(shown, texts[texts.IndexOf("Fakturanummer") + 1]);
        Assert.Equal(shown, texts[texts.IndexOf("Meddelande") + 1]);
    }

    [Fact]
    public void WritesNordicLettersTheEuroSignAndTheCharactersThatEndAText()
    {
        var draft = InvoiceDraft(new InvoiceRow("Åtgärd (fönster\\dörr) – 2 h", 2, Euros(1234.50m))) with { CustomerName = "Åsa Öberg" };

        var texts = TextsOf(Written(draft, number: 1));

        Assert.Contains("Åsa Öberg", texts);
        Assert.Contains("Åtgärd (fönster\\dörr) – 2 h", texts);
        Assert.Contains("2\u00A0469,00 €", texts);
    }

    [Theory]
    [InlineData("Łukasz Nowak", "Ł")]
    [InlineData("Kunden Ab 🙂", "🙂")]
    public void RefusesACharacterThatTheFontsDoNotHave(string customer, string character)
    {
        var result = InvoicePdf.Write(Prepared(InvoiceDraft() with { CustomerName = customer }), 1, Words);

        Assert.Equal(new PdfError(PdfErrorKind.UnsupportedCharacter, Rune.GetRuneAt(character, 0)), result.Error);
    }

    [Fact]
    public void FitsFifteenRowsOnThePageButRefusesMoreThanFit()
    {
        Assert.True(InvoicePdf.Write(Prepared(InvoiceDraft(Rows(15))), 1, Words).Succeeded);
        Assert.Equal(
            new PdfError(PdfErrorKind.DoesNotFitOnOnePage),
            InvoicePdf.Write(Prepared(InvoiceDraft(Rows(40))), 1, Words).Error);
    }

    /// <summary>
    /// The seller's name and contact are at the left of the title and the facts, so a long one wraps onto more lines
    /// instead of running into them.
    /// </summary>
    [Fact]
    public void WrapsALongSellerNameAndContactBeforeTheTitleAndTheFacts()
    {
        const string Name = "Skärgårdens Konsult och Redovisning Ab";
        const string Contact = "Anna Andersson, telefon 040 123 4567, anna@exempelbolaget.example";
        var seller = InvoicingSettings() with { CompanyName = Name, Invoicing = InvoiceTerms() with { Contact = Contact } };

        var result = InvoicePdf.Write(Prepared(InvoiceDraft(), seller), 1, Words);

        Assert.True(result.Succeeded, $"The invoice was not written: {result.Error}.");
        var texts = TextsOf(result.File!);
        var nameLines = texts[..texts.IndexOf("Exempelvägen 1")];
        var contactLines = texts[(texts.IndexOf("FO-nummer 1234567-8") + 1)..texts.IndexOf("Faktura")];
        Assert.Equal(Name, string.Join(' ', nameLines));
        Assert.Equal(Contact, string.Join(' ', contactLines));
        Assert.True(nameLines.Count > 1 && contactLines.Count > 1, "The name and the contact are on one line each.");
    }

    [Fact]
    public void WrapsALongDescriptionBetweenWordsWithinItsWidth()
    {
        var description = string.Join(' ', Enumerable.Repeat("Installation av skrivare och nätverk", 4));

        var lines = PdfPage.Wrap(description, PdfFont.Regular, 10, 240);

        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.True(PdfPage.TextWidth(PdfFont.Regular, 10, line) <= 240));
        Assert.Equal(description, string.Join(' ', lines));
    }

    [Fact]
    public void SplitsAWordThatIsWiderThanTheWidth()
    {
        var word = new string('W', 60);

        var lines = PdfPage.Wrap(word, PdfFont.Regular, 10, 240);

        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.True(PdfPage.TextWidth(PdfFont.Regular, 10, line) <= 240));
        Assert.Equal(word, string.Concat(lines));
    }

    private static byte[] Written(InvoiceDraft draft, int? number)
    {
        var result = InvoicePdf.Write(Prepared(draft), number, Words);
        Assert.True(result.Succeeded, $"The invoice was not written: {result.Error}.");
        return result.File!;
    }

    private static InvoiceRow[] Rows(int count) => [.. Enumerable.Range(1, count).Select(i => Row(10.00m) with { Description = $"Rad {i}" })];

    private static int Number(string file, string pattern) =>
        int.Parse(Regex.Match(file, pattern).Groups[1].Value, CultureInfo.InvariantCulture);

    /// <summary>The texts on the page, in the order they are written, read from the strings that the content shows.</summary>
    private static List<string> TextsOf(byte[] pdf)
    {
        var file = Encoding.ASCII.GetString(pdf);
        var start = file.IndexOf("stream\n", StringComparison.Ordinal) + "stream\n".Length;
        var content = file[start..file.IndexOf("\nendstream", start, StringComparison.Ordinal)];
        return [.. Regex.Matches(content, @"\(((?:\\.|[^\\)])*)\) Tj").Select(match => Unescaped(match.Groups[1].Value))];
    }

    /// <summary>A string of the content as text: its escapes undone, and its codes read as Windows-1252.</summary>
    private static string Unescaped(string escaped)
    {
        var codes = new List<byte>();
        for (var i = 0; i < escaped.Length; i++)
        {
            if (escaped[i] != '\\')
            {
                codes.Add((byte)escaped[i]);
            }
            else if (char.IsAsciiDigit(escaped[i + 1]))
            {
                codes.Add(Convert.ToByte(escaped.Substring(i + 1, 3), 8));
                i += 3;
            }
            else
            {
                codes.Add((byte)escaped[++i]);
            }
        }

        return Windows1252.GetString([.. codes]);
    }
}
