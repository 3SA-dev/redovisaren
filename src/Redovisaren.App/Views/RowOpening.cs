using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Redovisaren.App.Views;

/// <summary>
/// Lets Enter or a double-click on a row of a list run a command for the chosen row, such as opening the voucher of a
/// report's row. The command gets the chosen row.
/// </summary>
public static class RowOpening
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(RowOpening), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DataGrid list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return (ICommand?)list.GetValue(CommandProperty);
    }

    public static void SetCommand(DataGrid list, ICommand? value)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.SetValue(CommandProperty, value);
    }

    private static void OnCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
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
        var row = list.SelectedItem;
        if (GetCommand(list) is { } command && command.CanExecute(row))
        {
            command.Execute(row);
        }
    }
}
