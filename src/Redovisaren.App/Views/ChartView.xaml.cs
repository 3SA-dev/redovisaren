using System.Windows;
using System.Windows.Controls;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App.Views;

public partial class ChartView : UserControl
{
    public ChartView()
    {
        InitializeComponent();
        DataContextChanged += ListenForNewAccounts;
    }

    private void ListenForNewAccounts(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ChartViewModel oldChart)
        {
            oldChart.AccountAdded -= FocusNewAccount;
        }

        if (e.NewValue is ChartViewModel chart)
        {
            chart.AccountAdded += FocusNewAccount;
        }
    }

    /// <summary>Puts the cursor in the first field again, so that the next account can be typed at once.</summary>
    private void FocusNewAccount(object? sender, EventArgs e) => KeyboardFocus.MoveToFirst(NewAccountFields);
}
