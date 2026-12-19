using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The form that corrects a booked voucher with a new voucher that has the same lines on the opposite side. The
/// lines come from the voucher that is corrected, so only the date and the description can be changed.
/// </summary>
public sealed class CorrectionForm : ObservableObject
{
    private readonly VoucherBooks _books;
    private readonly Voucher _original;
    private readonly Action<Voucher> _booked;

    /// <summary>The date and the description that the form filled in, to tell whether the owner has changed them.</summary>
    private readonly (DateOnly? Date, string Description) _filledIn;

    /// <param name="books">Where the correction is booked.</param>
    /// <param name="original">The voucher to correct.</param>
    /// <param name="booked">Called with the correction after it is booked.</param>
    /// <param name="cancel">Closes the form without booking anything.</param>
    public CorrectionForm(VoucherBooks books, Voucher original, Action<Voucher> booked, Action cancel)
    {
        _books = books;
        _original = original;
        _booked = booked;
        Heading = Texts.Format(Strings.CorrectionHeading, original.Number);
        Hint = Texts.Format(Strings.CorrectionHint, original.Number);

        Header = new DateAndDescription(
            DateText.Format(original.CorrectionDate),
            Texts.Format(Strings.CorrectionDescription, original.Number, original.Description));
        _filledIn = (Header.TypedDate, Header.TrimmedDescription);
        Lines = LineRow.For(original.ReversedLines(), books.Chart);
        SaveCommand = new RelayCommand(Book);
        CancelCommand = new RelayCommand(cancel);
    }

    public string Heading { get; }

    /// <summary>What a correction does.</summary>
    public string Hint { get; }

    public DateAndDescription Header { get; }

    /// <summary>The lines that will be booked: the voucher's lines on the opposite side.</summary>
    public IReadOnlyList<LineRow> Lines { get; }

    /// <summary>Says next to the button that the correction was not booked, and why.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>
    /// Whether the date or the description is changed from what the form filled in, as they would be booked: another way
    /// to write the same date and spaces around the description do not count.
    /// </summary>
    public bool HasUnsavedChanges => (Header.TypedDate, Header.TrimmedDescription) != _filledIn;

    private void Book()
    {
        Problem = null;
        if (Header.ReadDate() is not { } date)
        {
            Problem = Strings.VoucherNotBooked;
            return;
        }

        var result = _books.File.BookCorrection(_books.Year, _original.Number, date, Header.TrimmedDescription);
        if (result.Voucher is not { } correction)
        {
            Problem = Texts.VoucherNotBooked(Header.ShowErrors(result.Errors, _books.Year), _books.Year);
            return;
        }

        _booked(correction);
    }
}
