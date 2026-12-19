using System.Windows;
using System.Windows.Controls;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App.Views;

/// <summary>Follows what a page with a list and a panel does by itself (see <see cref="IListWithPanel"/>).</summary>
public static class ListWithPanel
{
    /// <summary>
    /// Puts the cursor in the panel when it shows something that the owner did not choose in the list, and scrolls the
    /// list to a row that was just added, for each page model that the page shows.
    /// </summary>
    /// <param name="page">The page, whose data context is the page model.</param>
    /// <param name="list">The list.</param>
    /// <param name="panel">The part of the panel that takes the cursor.</param>
    public static void Follow(FrameworkElement page, DataGrid list, UIElement panel)
    {
        page.DataContextChanged += (_, e) =>
        {
            if (e.OldValue is IListWithPanel old)
            {
                old.PanelShown -= FocusPanel;
                old.RowAdded -= ScrollToRow;
            }

            if (e.NewValue is IListWithPanel shown)
            {
                shown.PanelShown += FocusPanel;
                shown.RowAdded += ScrollToRow;
            }
        };

        void FocusPanel(object? sender, EventArgs e) => KeyboardFocus.MoveToFirstAfterLayout(panel);

        void ScrollToRow(object? sender, object row) => list.ScrollIntoView(row);
    }
}
