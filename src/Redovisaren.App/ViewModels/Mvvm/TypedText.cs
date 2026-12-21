using Redovisaren.App.Resources;
using Redovisaren.Core;

namespace Redovisaren.App.ViewModels;

/// <summary>What the owner typed in a field, the way it is saved, so that every form saves the same text the same way.</summary>
internal static class TypedText
{
    /// <summary>The text without spaces around it, or null when nothing is typed: for a field that can be left empty.</summary>
    public static string? Optional(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>The text of a field with several lines, such as an address: with \n between the lines and no spaces around it.</summary>
    public static string Lines(string text) => text.ReplaceLineEndings("\n").Trim();

    /// <summary>The date typed in a field, or null with the error that says next to the field how to write a date.</summary>
    public static DateOnly? Date(string text, out string? error)
    {
        DateOnly? date = DateText.TryParse(text, out var day) ? day : null;
        error = date is null ? Strings.VoucherDateFormatError : null;
        return date;
    }
}
