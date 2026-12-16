using System.Windows;
using System.Windows.Input;

namespace Redovisaren.App.Views;

/// <summary>Moves the keyboard focus, so that the pages can be used without the mouse.</summary>
internal static class KeyboardFocus
{
    /// <summary>Puts the cursor on the first control inside an element that takes it, such as a field, a button or a scrolling area.</summary>
    public static void MoveToFirst(UIElement element) => element.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    /// <summary>Does <see cref="MoveToFirst"/> on a page as soon as it is shown.</summary>
    public static void MoveToFirstWhenShown(FrameworkElement page) => page.Loaded += (_, _) => MoveToFirst(page);
}
