using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class RestoreView : UserControl
{
    public RestoreView()
    {
        InitializeComponent();
        KeyboardFocus.MoveToFirstWhenShown(this);
    }
}
