using System.Runtime.CompilerServices;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Invoicing;

namespace Redovisaren.App.ViewModels;

/// <summary>A row of the form for a new invoice: what was sold, how many, and the price of one with VAT, as the owner types them.</summary>
public sealed class InvoiceRowForm : ObservableObject
{
    private readonly Action _changed;

    /// <param name="changed">Called when a field changes, so that the form can show its sums again.</param>
    /// <param name="remove">Takes the row away from the form.</param>
    public InvoiceRowForm(Action changed, Action<InvoiceRowForm> remove)
    {
        _changed = changed;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public string Description
    {
        get;
        set => SetInput(ref field, value);
    } = "";

    /// <summary>How many, such as hours. Most rows are one of something, so the row starts with 1.</summary>
    public string Quantity
    {
        get;
        set => SetInput(ref field, value);
    } = "1";

    public string UnitPrice
    {
        get;
        set => SetInput(ref field, value);
    } = "";

    /// <summary>The row's amount with VAT, without the euro sign as in the other columns of amounts, or empty while it is not known.</summary>
    public string Amount => TypedRow is { IsTooLarge: false } row ? row.Amount.ToString() : "";

    /// <summary>Why the row cannot be on the invoice, said under it.</summary>
    public string? Error
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ICommand RemoveCommand { get; }

    /// <summary>Whether the owner has typed what was sold or its price. The quantity does not count, since it starts as 1.</summary>
    public bool HasInput => !string.IsNullOrWhiteSpace(Description) || !string.IsNullOrWhiteSpace(UnitPrice);

    /// <summary>The row as typed, or null while the quantity or the price is not a number.</summary>
    public InvoiceRow? TypedRow =>
        NumberText.TryParse(Quantity, out var quantity) && Money.TryParse(UnitPrice, out var price)
            ? new InvoiceRow(Description.Trim(), quantity, price)
            : null;

    /// <summary>The row as typed, or null after saying under it which number cannot be read.</summary>
    public InvoiceRow? ReadRow()
    {
        Error = !NumberText.TryParse(Quantity, out _) ? Strings.QuantityNotANumber
            : !Money.TryParse(UnitPrice, out _) ? Strings.AmountNotAnAmount
            : null;
        return TypedRow;
    }

    /// <summary>Sets a field that the amount is made from, and tells the form, if it changed.</summary>
    private void SetInput(ref string field, string value, [CallerMemberName] string propertyName = "")
    {
        if (SetProperty(ref field, value, propertyName))
        {
            OnPropertyChanged(nameof(Amount));
            _changed();
        }
    }
}
