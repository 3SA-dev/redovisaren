using System.Windows.Controls;
using Redovisaren.App.Resources;

namespace Redovisaren.App.Views;

/// <summary>
/// A column of numbers that run in a series, such as voucher numbers, in a list, headed "Nr". It has room for a number
/// with four digits, so that its width does not change while the rows scroll, as <see cref="DateColumn"/> explains.
/// </summary>
public sealed class SerialNumberColumn : DataGridTextColumn
{
    public SerialNumberColumn()
    {
        Width = 40;
        Header = Strings.SerialNumberColumn;
    }
}
