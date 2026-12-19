using System.Windows.Controls;

namespace Redovisaren.App.Views;

public partial class ChartView : UserControl
{
    public ChartView()
    {
        InitializeComponent();

        // The cursor goes to the first field of the form for a new account, so that an account can be typed at once.
        ListWithPanel.Follow(this, List, NewAccountFields);
    }
}
