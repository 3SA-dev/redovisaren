using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class NewFileView : UserControl
{
    public NewFileView()
    {
        InitializeComponent();
        KeyboardFocus.MoveToFirstWhenShown(this);
    }
}
