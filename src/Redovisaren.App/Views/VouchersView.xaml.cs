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

        // The page opens with the form for a new voucher, ready to type in, unless the owner goes through the parts of
        // the books with the arrow keys and passes this page.
        Loaded += (_, _) =>
        {
            if (!KeyboardFocus.IsChoosingPageWithKeys)
            {
                FocusPanel();
            }
        };
    }

    private void ListenToPage(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is VouchersViewModel oldPage)
        {
            oldPage.PanelShown -= FocusPanel;
            oldPage.RowAdded -= ScrollToRow;
        }

        if (e.NewValue is VouchersViewModel page)
        {
            page.PanelShown += FocusPanel;
            page.RowAdded += ScrollToRow;
        }
    }

    private void FocusPanel(object? sender, EventArgs e) => FocusPanel();

    /// <summary>
    /// Puts the cursor on the first control in the panel that takes it. A panel that was just chosen gets its controls
    /// when WPF lays out the page, so the cursor is moved after that.
    /// </summary>
    private void FocusPanel() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => KeyboardFocus.MoveToFirst(PanelHost));

    private void ScrollToRow(object? sender, VoucherRow row) => List.ScrollIntoView(row);
}
