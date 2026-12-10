using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class StartView : UserControl
{
    public StartView()
    {
        InitializeComponent();
        KeyboardFocus.MoveToFirstWhenShown(this);
    }
}
