namespace Redovisaren.App.ViewModels;

/// <summary>What the owner typed in a field, the way it is saved, so that every form saves the same text the same way.</summary>
internal static class TypedText
{
    /// <summary>The text without spaces around it, or null when nothing is typed: for a field that can be left empty.</summary>
    public static string? Optional(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>The text of a field with several lines, such as an address: with \n between the lines and no spaces around it.</summary>
    public static string Lines(string text) => text.ReplaceLineEndings("\n").Trim();
}
