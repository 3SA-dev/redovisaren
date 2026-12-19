using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App.Views;

/// <summary>
/// The books. Files can be dropped anywhere on them, so every place under them takes drops (AllowDrop is inherited),
/// and the handlers here decide what may be dropped where.
/// </summary>
public partial class BooksView : UserControl
{
    public BooksView() => InitializeComponent();

    /// <summary>
    /// Shows while something is dragged over the window whether it can be dropped. Files can be dropped anywhere, also on
    /// a text field, which would refuse them, so the events are taken before a field sees them.
    /// </summary>
    private void ShowWhetherFilesCanBeDropped(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
        else
        {
            RefuseOutsideTextFields(e);
        }
    }

    /// <summary>
    /// Takes dropped files. The drop is answered as a copy, so that the program the files come from, such as Explorer,
    /// never takes it as a move and removes them. The files are stored after that program has its answer, so that it
    /// does not wait while they are stored, and an error while they are stored reaches the program's error message as
    /// any other error does.
    /// </summary>
    private void DropFiles(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && DataContext is BooksViewModel books)
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            Dispatcher.BeginInvoke(() => books.DropFiles(paths));
        }
        else
        {
            RefuseOutsideTextFields(e);
        }
    }

    /// <summary>
    /// Chooses the part that shows in the list again when the owner chose another part but kept the changes on the page
    /// (see BooksViewModel.SelectedSection). The list takes another choice only once its own change is done, so it is
    /// chosen afterwards, and the cursor goes with it, so that the arrow keys go on from the part that shows.
    /// </summary>
    private void ChooseShownPart(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not BooksViewModel books || SectionList.SelectedItem is null
            || Equals(SectionList.SelectedItem, books.SelectedSection))
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            SectionList.SelectedItem = books.SelectedSection;
            (SectionList.ItemContainerGenerator.ContainerFromItem(books.SelectedSection) as ListBoxItem)?.Focus();
        });
    }

    /// <summary>
    /// Refuses something other than files, such as text, unless it is dragged over a text field, which takes it as
    /// usual. Elsewhere nothing would take it, and text let go there would count as moved, so that the field it was
    /// dragged from would lose it.
    /// </summary>
    private static void RefuseOutsideTextFields(DragEventArgs e)
    {
        if (!IsInTextField(e.OriginalSource as DependencyObject))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }
    }

    /// <summary>Whether something under the pointer is a text field or a part of one.</summary>
    private static bool IsInTextField(DependencyObject? element)
    {
        while (element is not null and not TextBoxBase)
        {
            element = element is Visual or Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return element is not null;
    }
}
