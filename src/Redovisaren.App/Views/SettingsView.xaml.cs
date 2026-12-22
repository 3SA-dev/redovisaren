using System.Windows;
using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        FollowWithCursor(NewSalesAccountForm, SalesAccount);
        FollowWithCursor(NewReceivablesAccountForm, ReceivablesAccount);
    }

    /// <summary>
    /// Puts the cursor in a form for a new account when it opens, so that the account can be typed at once, and back in
    /// its list when the form closes with the cursor in it, as after the account is added: a control that is hidden
    /// loses the cursor, and the page would otherwise have to be tabbed through from the top.
    /// </summary>
    private static void FollowWithCursor(UIElement form, UIElement list) =>
        form.IsVisibleChanged += (_, _) =>
        {
            if (form.IsVisible)
            {
                KeyboardFocus.MoveToFirstAfterLayout(form);
            }
            else if (form.IsKeyboardFocusWithin)
            {
                list.Focus();
            }
        };
}
