using System.Windows.Controls;
using Redovisaren.App.Resources;

namespace Redovisaren.App.Views;

/// <summary>
/// A column of dates in a list, headed "Datum". It has room for the longest date, as in "31.12.2026", so that its width
/// does not change while the rows scroll: a list makes only the rows in sight, and a column that fits its text would
/// grow as longer dates came into sight.
/// </summary>
public sealed class DateColumn : DataGridTextColumn
{
    public DateColumn()
    {
        Width = 80;
        Header = Strings.DateColumn;
    }
}
