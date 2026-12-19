using System.Windows;

namespace Redovisaren.App;

/// <summary>What the owner is about to do that takes away a page with changes that are not saved.</summary>
public enum Leaving
{
    /// <summary>Choosing another part of the books on the left.</summary>
    OtherPart,

    /// <summary>Closing the file with Stäng filen.</summary>
    File,

    /// <summary>Closing the program's window.</summary>
    Program,
}

/// <summary>
/// The question before changes that are not saved are lost. An interface, so that the program's pages can be drawn for
/// screenshots without the window.
/// </summary>
public interface IUnsavedChangesQuestion
{
    /// <summary>Asks whether to go on and lose the changes on a page. Returns whether to go on.</summary>
    /// <param name="page">The name of the part of the books whose page has the changes, such as Verifikat.</param>
    /// <param name="leaving">What the owner is about to do.</param>
    /// <param name="whatStays">What stays although the changes are lost, such as attached documents, or null.</param>
    bool MayLose(string page, Leaving leaving, string? whatStays);
}

/// <summary>The question in a window of its own over the program's window.</summary>
public sealed class UnsavedChangesQuestion : IUnsavedChangesQuestion
{
    public bool MayLose(string page, Leaving leaving, string? whatStays) =>
        new UnsavedChangesWindow(page, leaving, whatStays) { Owner = Application.Current.MainWindow }.ShowDialog() == true;
}
