using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App.Views;

public partial class VouchersView : UserControl
{
    public VouchersView()
    {
        InitializeComponent();
        DataContextChanged += ListenToPage;

        // The page opens with the form for a new voucher, ready to type in.
        Loaded += (_, _) => FocusPanel();
    }

    private void ListenToPage(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is VouchersViewModel oldPage)
        {
            oldPage.FormShown -= FocusPanel;
            oldPage.RowAdded -= ScrollToRow;
        }

        if (e.NewValue is VouchersViewModel page)
        {
            page.FormShown += FocusPanel;
            page.RowAdded += ScrollToRow;
        }
    }

    private void FocusPanel(object? sender, EventArgs e) => FocusPanel();

    /// <summary>
    /// Puts the cursor in the first field of the panel. A panel that was just chosen gets its fields when WPF
    /// lays out the page, so the cursor is moved after that.
    /// </summary>
    private void FocusPanel() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => KeyboardFocus.MoveToFirst(PanelHost));

    private void ScrollToRow(object? sender, VoucherRow row) => List.ScrollIntoView(row);

    /// <summary>Shows the chosen voucher also when the program chooses it, such as a correction that was just booked.</summary>
    private void ScrollToSelected(object sender, SelectionChangedEventArgs e)
    {
        if (List.SelectedItem is { } row)
        {
            List.ScrollIntoView(row);
        }
    }
}
