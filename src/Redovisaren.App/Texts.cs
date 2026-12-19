using System.Globalization;
using System.IO;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App;

/// <summary>
/// Turns the values and errors of the bookkeeping core and the bookkeeping file into Swedish text.
/// The texts themselves are in Resources/Strings.resx.
/// </summary>
public static partial class Texts
{
    /// <summary>Fills in a text from Strings.resx that has places such as {0}.</summary>
    public static string Format(string text, params object?[] values) => string.Format(CultureInfo.CurrentCulture, text, values);

    /// <summary>
    /// Fills in the time now, as in "kl. 16.42", in a text that says that something was saved. The text
    /// stays in sight while the fields are changed again, so it says when the save was.
    /// </summary>
    /// <param name="text">The text, with the time as {0}.</param>
    /// <param name="values">The text's other values, {1} and on, such as the number of a booked voucher.</param>
    public static string SavedNow(string text, params object?[] values) => Format(text, [ClockTime(DateTime.Now), .. values]);

    /// <summary>A date and a time of day, as in "18.12.2026 kl. 16.45".</summary>
    public static string DateAndTime(DateTime time) => Format(Strings.DateAndTime, DateText.Format(DateOnly.FromDateTime(time)), ClockTime(time));

    /// <summary>An amount with the euro sign: "1 234,56 €".</summary>
    public static string Euros(Money amount) => Format(Strings.Euros, amount);

    /// <summary>The days from one date to another, as "1.1.2026–31.12.2026".</summary>
    public static string Period(DateOnly start, DateOnly end) => $"{DateText.Format(start)}–{DateText.Format(end)}";

    /// <summary>A fiscal year as "1.1.2026–31.12.2026".</summary>
    public static string Period(FiscalYear year) => Period(year.Start, year.End);

    /// <summary>All fiscal years in a file, oldest first.</summary>
    public static string Periods(IEnumerable<FiscalYear> years) => string.Join(", ", years.Select(Period));

    /// <summary>An account as the program shows it: "1910 Bankkonto".</summary>
    public static string Account(Account account) => $"{account.Number} {account.Name}";

    /// <summary>An account in the books, with its name from the chart: "1910 Bankkonto".</summary>
    /// <remarks>An account in the books is always in the chart, since an account that is used cannot be removed.</remarks>
    public static string Account(ChartOfAccounts chart, string number) =>
        chart.TryGet(number, out var account) ? Account(account) : number;

    public static string TypeName(AccountType type) => type switch
    {
        AccountType.Asset => Strings.AccountTypeAsset,
        AccountType.Liability => Strings.AccountTypeLiability,
        AccountType.Equity => Strings.AccountTypeEquity,
        AccountType.Revenue => Strings.AccountTypeRevenue,
        AccountType.Expense => Strings.AccountTypeExpense,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>A sentence about a file with the file's name in front, as in "kvitto.pdf: Filen är tom.".</summary>
    public static string WithFileName(string path, string sentence) => Format(Strings.WithFileName, Path.GetFileName(path), sentence);

    /// <summary>Sentences on lines of their own, such as why each of several files was not taken, or null when there are none.</summary>
    public static string? OnePerLine(IReadOnlyCollection<string> sentences) => sentences.Count == 0 ? null : string.Join(Environment.NewLine, sentences);

    /// <summary>A sentence that names vouchers or accounts by their numbers, as in "3, 7", or null when there are none.</summary>
    /// <param name="format">The sentence, with {0} where the numbers go.</param>
    /// <param name="numbers">The numbers.</param>
    private static string? NumberSentence<T>(string format, IEnumerable<T> numbers)
    {
        var list = numbers.ToList();
        return list.Count > 0 ? Format(format, string.Join(", ", list)) : null;
    }

    /// <summary>A time of day as the program writes it, as in "16.45".</summary>
    private static string ClockTime(DateTime time) => time.ToString("H.mm", CultureInfo.InvariantCulture);
}
