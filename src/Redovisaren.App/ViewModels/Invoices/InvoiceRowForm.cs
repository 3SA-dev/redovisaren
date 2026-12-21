using System.Runtime.CompilerServices;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Invoicing;

namespace Redovisaren.App.ViewModels;

/// <summary>A row of the form for a new invoice: what was sold, how many, and the price of one with VAT, as the owner types them.</summary>
public sealed class InvoiceRowForm : ObservableObject
{
    /// <param name="form">The form that the row is on.</param>
    public InvoiceRowForm(InvoiceForm form) => RemoveCommand = new RelayCommand(() => form.Rows.Remove(this));

    public string Description
    {
        get;
        set => SetProperty(ref field, value);
    } = "";

    /// <summary>How many, such as hours. Most rows are one of something, so the row starts with 1.</summary>
    public string Quantity
    {
        get;
        set => SetAmountPart(ref field, value);
    } = "1";

    public string UnitPrice
    {
        get;
        set => SetAmountPart(ref field, value);
    } = "";

    /// <summary>The row's amount with VAT, without the euro sign as in the other columns of amounts, or empty while it is not known.</summary>
    public string Amount => TypedRow?.Amount?.ToString() ?? "";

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

    /// <summary>Sets the quantity or the price, which the amount is made from.</summary>
    private void SetAmountPart(ref string field, string value, [CallerMemberName] string propertyName = "")
    {
        if (SetProperty(ref field, value, propertyName))
        {
            OnPropertyChanged(nameof(Amount));
        }
    }
}
