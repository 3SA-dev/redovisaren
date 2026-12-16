using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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
    /// Puts the cursor in the panel: in a form's first field, or in a booked voucher's scrolling area. A panel that was
    /// just chosen gets its controls when WPF lays out the page, so the cursor is moved after that.
    /// </summary>
    private void FocusPanel() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => KeyboardFocus.MoveToFirst(PanelHost));

    private void ScrollToRow(object? sender, VoucherRow row) => List.ScrollIntoView(row);

    /// <summary>
    /// Runs a form's shortcut, such as Ctrl+Enter, when the cursor is on a button. A button takes Enter, also with
    /// Ctrl, as a press of itself, so Ctrl+Enter on "Bifoga fil…" or "Ta bort" would otherwise press that button
    /// instead of booking. Other controls get the key first as usual: in an open list, Ctrl+Enter only chooses the
    /// highlighted item, and the next Ctrl+Enter books. The key is used up also while the shortcut cannot run.
    /// </summary>
    private void RunShortcutOnButton(object sender, KeyEventArgs e)
    {
        var form = (UIElement)sender;
        if (e.OriginalSource is not ButtonBase
            || form.InputBindings.OfType<InputBinding>().FirstOrDefault(binding => binding.Gesture.Matches(form, e)) is not { } shortcut)
        {
            return;
        }

        if (shortcut.Command.CanExecute(shortcut.CommandParameter))
        {
            shortcut.Command.Execute(shortcut.CommandParameter);
        }

        e.Handled = true;
    }
}
