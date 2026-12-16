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
    private readonly VoucherBooks _books;
    private readonly Action<Voucher> _booked;

    /// <summary>
    /// The fields that stay for the next voucher, the date and who paid, as the last booking left them. Null once the
    /// form has been tried again.
    /// </summary>
    private (string Date, PaymentMethod? PaidWith)? _keptFromBooking;

    /// <param name="books">Where vouchers are booked.</param>
    /// <param name="booked">Called with the voucher after the form has booked it.</param>
    public VoucherForm(VoucherBooks books, Action<Voucher> booked)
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
        SaveCommand = new RelayCommand(Book, () => !IsFreeTab || Free.IsBalanced);
    }

    public DateAndDescription Header { get; }

    public ReceiptFields Receipt { get; }

    public FreeLines Free { get; }

    public DraftDocuments Documents { get; }

    /// <summary>Whether the Fri tab is chosen, so that its lines are booked instead of the receipt's.</summary>
    public bool IsFreeTab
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

    /// <summary>Whether the form is still as the last booking left it: emptied, with the same date and the same payer.</summary>
    private bool IsAsBookingLeftIt =>
        _keptFromBooking == (Header.Date, Receipt.PaymentMethod)
        && string.IsNullOrWhiteSpace(Header.Description) && Receipt.IsEmpty && Free.IsEmpty && Documents.Rows.Count == 0;

    private void Book()
    {
        // A second press while the form is as the booking left it, such as the second click of a double-click, keeps
        // saying what was booked, instead of what the empty form lacks.
        if (IsAsBookingLeftIt)
        {
            return;
        }

        _keptFromBooking = null;
        Status = Problem = null;
        var date = Header.ReadDate();
        var lines = IsFreeTab ? Free.TryBuildLines() : Receipt.TryBuildLines();
        if (date is not { } day || lines is null)
        {
            Problem = Strings.VoucherNotBooked;
            return;
        }

        var documents = Documents.Ids;
        var result = _books.File.Book(_books.Year, new VoucherDraft(day, Header.TrimmedDescription, lines), documents);
        if (result.Voucher is not { } voucher)
        {
            var others = Header.ShowErrors(result.Errors, _books.Year);
            if (IsFreeTab)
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
        _keptFromBooking = (Header.Date, Receipt.PaymentMethod);

        // The underlag can come later, such as a receipt found afterwards, but the owner must see that it is missing.
        Status = Texts.SavedNow(documents.Count > 0 ? Strings.VoucherBooked : Strings.VoucherBookedWithoutDocuments, voucher.Number);
        _booked(voucher);
    }
}
