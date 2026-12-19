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
        Templates = new ReceiptTemplates(books, Header, Receipt);
        Free = new FreeLines(books.AccountChoices);
        Documents = new DraftDocuments(books);
        Header.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DateAndDescription.Date))
            {
                Receipt.ShowDate(Header.TypedDate);
            }
        };

        // Bokför can be pressed once there is something to book: on Fri when the lines balance, and on Kvitto, whose
        // lines always balance, once the description, a receipt field or a document is filled in (see HasInput), so
        // that a press shows what is missing. The emptied form after a booking cannot be pressed, so a double-click
        // books once and the form keeps saying what it booked.
        SaveCommand = new RelayCommand(Book, () => IsFreeTab ? Free.IsBalanced : HasInput);
    }

    public DateAndDescription Header { get; }

    public ReceiptFields Receipt { get; }

    /// <summary>The templates on the Kvitto tab, which fill in the description and the receipt, or are made from them.</summary>
    public ReceiptTemplates Templates { get; }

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

    /// <summary>
    /// Whether anything is filled in that would be lost with the form: what <see cref="HasInput"/> counts, and the rows on
    /// the Fri tab, which stay while the Kvitto tab is chosen.
    /// </summary>
    public bool HasUnsavedChanges => HasInput || Free.HasInput;

    /// <summary>
    /// That the attached documents stay if the form is lost, when there are any: they are stored at once, and wait in
    /// the inbox or belong to the vouchers they were booked with (see <see cref="DraftDocuments"/>).
    /// </summary>
    public string? WhatStays => Documents.Rows.Count > 0 ? Strings.AttachedDocumentsStay : null;

    /// <summary>
    /// Whether the description, the receipt or the documents have anything in them. The date and who paid do not count,
    /// since they stay from the last voucher.
    /// </summary>
    private bool HasInput => !string.IsNullOrWhiteSpace(Header.Description) || !Receipt.IsEmpty || Documents.Rows.Count > 0;

    private void Book()
    {
        Status = Problem = null;
        var date = Header.ReadDate();
        var lines = IsFreeTab ? Free.TryBuildLines() : Receipt.TryBuildLines();
        var hasDocument = Documents.RequireOne();
        if (date is not { } day || lines is null || !hasDocument)
        {
            Problem = Strings.VoucherNotBooked;
            return;
        }

        var result = _books.File.Book(_books.Year, new VoucherDraft(day, Header.TrimmedDescription, lines), Documents.Ids);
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

        ClearForNextVoucher();
        Status = Texts.SavedNow(Strings.VoucherBooked, voucher.Number);
        _booked(voucher);
    }

    /// <summary>
    /// Empties the form after a booking. The date, who paid and the chosen template stay, since vouchers often come
    /// several from one day, one statement and one template.
    /// </summary>
    private void ClearForNextVoucher()
    {
        Header.ClearDescription();
        Receipt.Clear();
        Templates.ClearStatus();
        Free.Clear();
        Documents.Clear();
    }
}
