using System.Windows;
using System.Windows.Controls;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App.Views;

public partial class ChartView : UserControl
{
    public ChartView()
    {
        InitializeComponent();
        DataContextChanged += ListenToChart;
    }

    private void ListenToChart(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ChartViewModel oldChart)
        {
            oldChart.NewAccountShown -= FocusNewAccount;
            oldChart.RowAdded -= ScrollToRow;
        }

        if (e.NewValue is ChartViewModel chart)
        {
            chart.NewAccountShown += FocusNewAccount;
            chart.RowAdded += ScrollToRow;
        }
    }

    /// <summary>Puts the cursor in the first field of the form for a new account, so that an account can be typed at once.</summary>
    private void FocusNewAccount(object? sender, EventArgs e) => KeyboardFocus.MoveToFirstAfterLayout(NewAccountFields);

    private void ScrollToRow(object? sender, AccountRow row) => List.ScrollIntoView(row);
}
