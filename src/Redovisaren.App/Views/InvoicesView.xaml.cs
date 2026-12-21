using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class InvoicesView : UserControl
{
    public InvoicesView()
    {
        InitializeComponent();
        ListWithPanel.Follow(this, List, PanelHost);
    }
}
