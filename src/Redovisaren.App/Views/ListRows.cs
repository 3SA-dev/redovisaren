using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Redovisaren.App.Views;

/// <summary>
/// What a list of rows does beyond WPF's own list. With <c>KeepChosenInSight</c> the list scrolls to its chosen row
/// when it is shown, for example when a report opens a voucher in the list of vouchers, or the owner comes back to a
/// report. With <c>OpenCommand</c>, Enter or a double-click on a row runs a command for the chosen row, such as
/// opening the voucher of a report's row.
/// </summary>
public static class ListRows
{
    public static readonly DependencyProperty KeepChosenInSightProperty = DependencyProperty.RegisterAttached(
        "KeepChosenInSight", typeof(bool), typeof(ListRows), new PropertyMetadata(false, OnKeepChosenInSightChanged));

    public static readonly DependencyProperty OpenCommandProperty = DependencyProperty.RegisterAttached(
        "OpenCommand", typeof(ICommand), typeof(ListRows), new PropertyMetadata(null, OnOpenCommandChanged));

    public static bool GetKeepChosenInSight(DataGrid list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return (bool)list.GetValue(KeepChosenInSightProperty);
    }

    public static void SetKeepChosenInSight(DataGrid list, bool value)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.SetValue(KeepChosenInSightProperty, value);
    }

    public static ICommand? GetOpenCommand(DataGrid list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return (ICommand?)list.GetValue(OpenCommandProperty);
    }

    public static void SetOpenCommand(DataGrid list, ICommand? value)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.SetValue(OpenCommandProperty, value);
    }

    private static void OnKeepChosenInSightChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var list = (DataGrid)element;
        list.Loaded -= ScrollToChosen;
        if ((bool)e.NewValue)
        {
            list.Loaded += ScrollToChosen;
        }
    }

    private static void ScrollToChosen(object sender, RoutedEventArgs e)
    {
        var list = (DataGrid)sender;
        if (list.SelectedItem is { } row)
        {
            list.ScrollIntoView(row);
        }
    }

    private static void OnOpenCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var list = (DataGrid)element;
        list.PreviewKeyDown -= OpenOnEnter;
        list.MouseDoubleClick -= OpenOnDoubleClick;
        if (e.NewValue is not null)
        {
            list.PreviewKeyDown += OpenOnEnter;
            list.MouseDoubleClick += OpenOnDoubleClick;
        }
    }

    /// <summary>
    /// Opens the chosen row on Enter. The list would otherwise move to the next row, so Enter does nothing on a row
    /// that cannot be opened, such as a row of sums.
    /// </summary>
    private static void OpenOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            Open((DataGrid)sender);
            e.Handled = true;
        }
    }

    /// <summary>Opens the chosen row on a double-click on a row. A double-click on a heading or below the rows does nothing.</summary>
    private static void OpenOnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var list = (DataGrid)sender;
        if (e.ChangedButton == MouseButton.Left
            && e.OriginalSource is DependencyObject clicked
            && ItemsControl.ContainerFromElement(list, clicked) is DataGridRow)
        {
            Open(list);
            e.Handled = true;
        }
    }

    private static void Open(DataGrid list)
    {
        if (GetOpenCommand(list) is { } command && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
