using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The form for a new voucher: the date and the description, the lines from one of two tabs, Kvitto or Fri, and the
/// documents. The form is the draft. The voucher is saved when it is booked, and then it can no longer be changed.
/// </summary>
public sealed class VoucherForm : ObservableObject
{
    public const int ReceiptTab = 0;
    public const int FreeTab = 1;

    private readonly VoucherBooks _books;
    private readonly Action _booked;

    /// <param name="books">Where vouchers are booked.</param>
    /// <param name="booked">Called after the form has booked a voucher.</param>
    public VoucherForm(VoucherBooks books, Action booked)
    {
        _books = books;
        _booked = booked;

        // A voucher is often made the day the money moves. Outside the fiscal year the owner types the date.
        var today = DateOnly.FromDateTime(DateTime.Today);
        Header = new DateAndDescription(books.Year.Contains(today) ? DateText.Format(today) : "", "");
        Receipt = new ReceiptFields(books, Header.TypedDate);
        Free = new FreeLines(books.AccountChoices);
        Documents = new DraftDocuments(books);
        Header.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DateAndDescription.Date))
            {
                Receipt.ShowDate(Header.TypedDate);
            }
        };

        // The lines of a receipt always balance, so there the button is pressed to see what is missing.
        SaveCommand = new RelayCommand(Book, () => SelectedTab == ReceiptTab || Free.IsBalanced);
    }

    public DateAndDescription Header { get; }

    public ReceiptFields Receipt { get; }

    public FreeLines Free { get; }

    public DraftDocuments Documents { get; }

    /// <summary><see cref="ReceiptTab"/> or <see cref="FreeTab"/>: the tab whose lines are booked.</summary>
    public int SelectedTab
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>What the last booking did.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Says next to the button that the voucher was not booked, and why.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand SaveCommand { get; }

    private void Book()
    {
        Status = Problem = null;
        var date = Header.ReadDate();
        var lines = SelectedTab == ReceiptTab ? Receipt.TryBuildLines(date) : Free.TryBuildLines();
        if (date is not { } day || lines is null)
        {
            Problem = Strings.VoucherNotBooked;
            return;
        }

        var result = _books.File.Book(_books.Year, new VoucherDraft(day, Header.TrimmedDescription, lines), Documents.Ids);
        if (result.Voucher is not { } voucher)
        {
            var others = Header.ShowErrors(result.Errors, _books.Year);
            if (SelectedTab == FreeTab)
            {
                others = Free.ShowErrors(others, _books.Year);
            }

            Problem = Texts.VoucherNotBooked(others, _books.Year);
            return;
        }

        Header.ClearDescription();
        Receipt.Clear();
        Free.Clear();
        Documents.Clear();
        Status = Texts.SavedNow(Strings.VoucherBooked, voucher.Number);
        _booked();
    }
}
