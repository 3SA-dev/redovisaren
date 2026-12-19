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

        // The same date puts the correction in the same VAT period as the voucher, and an error in a VAT return
        // is corrected for the period it is in (docs/regler.md).
        Header = new DateAndDescription(
            DateText.Format(original.Date),
            Texts.Format(Strings.CorrectionDescription, original.Number, original.Description));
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
