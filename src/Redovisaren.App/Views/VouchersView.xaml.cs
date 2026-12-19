using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class VouchersView : UserControl
{
    public VouchersView()
    {
        InitializeComponent();
        ListWithPanel.Follow(this, List, PanelHost);

        // The page opens with the form for a new voucher, ready to type in, unless the owner goes through the parts of
        // the books with the arrow keys and passes this page.
        Loaded += (_, _) =>
        {
            if (!KeyboardFocus.IsChoosingPageWithKeys)
            {
                KeyboardFocus.MoveToFirstAfterLayout(PanelHost);
            }
        };
    }
}
