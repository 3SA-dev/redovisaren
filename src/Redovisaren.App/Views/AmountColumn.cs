using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Redovisaren.App.Views;

/// <summary>
/// A column of amounts in a list. Its heading and its amounts end at the right, so that the digits line up, and it has
/// room for 9 999 999,99, so that its width does not change while the rows scroll.
/// </summary>
public sealed class AmountColumn : DataGridTextColumn
{
    private static readonly Style Heading = new(typeof(DataGridColumnHeader))
    {
        Setters = { new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Right) },
    };

    private static readonly Style Cell = new(typeof(TextBlock), DefaultElementStyle)
    {
        Setters = { new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right) },
    };

    public AmountColumn()
    {
        Width = 110;
        HeaderStyle = Heading;
        ElementStyle = Cell;
    }
}
