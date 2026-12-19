using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Redovisaren.App.Views;

/// <summary>Moves the keyboard focus, so that the pages can be used without the mouse.</summary>
public static class KeyboardFocus
{
    /// <summary>
    /// Marks a list that chooses which page shows, such as the parts of the books. The list's items inherit the mark, so
    /// that it tells whether the cursor is in the list.
    /// </summary>
    public static readonly DependencyProperty ChoosesPageProperty = DependencyProperty.RegisterAttached(
        "ChoosesPage", typeof(bool), typeof(KeyboardFocus), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetChoosesPage(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(ChoosesPageProperty);
    }

    public static void SetChoosesPage(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ChoosesPageProperty, value);
    }

    /// <summary>
    /// Whether the owner goes through a list that chooses the page with the keys, such as the arrow keys. A page that is
    /// shown then leaves the cursor in the list, so that the next key goes on through it. After a click in the list the
    /// page may take the cursor.
    /// </summary>
    public static bool IsChoosingPageWithKeys =>
        Keyboard.FocusedElement is DependencyObject focused && GetChoosesPage(focused)
        && InputManager.Current.MostRecentInputDevice is KeyboardDevice;

    /// <summary>Puts the cursor on the first control inside an element that takes it, such as a field, a button or a scrolling area.</summary>
    private static void MoveToFirst(UIElement element) => element.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    /// <summary>
    /// Does <see cref="MoveToFirst"/> once WPF has laid out the page, for an element whose controls are about to be
    /// shown, such as a panel that was just chosen: a control that is not shown yet cannot take the cursor.
    /// </summary>
    public static void MoveToFirstAfterLayout(UIElement element) =>
        element.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => MoveToFirst(element));

    /// <summary>Does <see cref="MoveToFirst"/> on a page as soon as it is shown.</summary>
    public static void MoveToFirstWhenShown(FrameworkElement page) => page.Loaded += (_, _) => MoveToFirst(page);
}
