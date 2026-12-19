using System.Windows;
using Redovisaren.App.Resources;

namespace Redovisaren.App;

/// <summary>The window that asks whether to lose the changes on a page. It closes with true when the owner goes on.</summary>
public partial class UnsavedChangesWindow : Window
{
    /// <param name="page">The name of the part of the books whose page has the changes, such as Verifikat.</param>
    /// <param name="leaving">What the owner is about to do.</param>
    /// <param name="whatStays">What stays although the changes are lost, or null.</param>
    public UnsavedChangesWindow(string page, Leaving leaving, string? whatStays)
    {
        InitializeComponent();
        (QuestionText.Text, GoOnButton.Content) = leaving switch
        {
            Leaving.OtherPart => (Texts.Format(Strings.LeavePageQuestion, page), Strings.LeaveWithoutSavingButton),
            Leaving.File => (Strings.CloseFileQuestion, Strings.CloseWithoutSavingButton),
            Leaving.Program => (Strings.CloseProgramQuestion, Strings.CloseWithoutSavingButton),
            _ => throw new ArgumentOutOfRangeException(nameof(leaving)),
        };
        var lost = Texts.Format(Strings.UnsavedChangesLost, page);
        ConsequenceText.Text = whatStays is null ? lost : $"{lost} {whatStays}";
    }

    private void GoOn(object sender, RoutedEventArgs e) => DialogResult = true;
}
