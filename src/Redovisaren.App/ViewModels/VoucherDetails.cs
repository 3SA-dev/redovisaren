using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A booked voucher, chosen in the list: what it says, its documents, and whether it corrects another voucher or is
/// corrected.
/// </summary>
public sealed class VoucherDetails
{
    /// <param name="books">Where the voucher is booked.</param>
    /// <param name="voucher">The voucher.</param>
    /// <param name="correction">The voucher that corrects it, or null while it is not corrected.</param>
    /// <param name="status">What was just done, such as booking this voucher, or null.</param>
    /// <param name="correct">Opens the form that corrects the voucher.</param>
    public VoucherDetails(VoucherBooks books, Voucher voucher, Voucher? correction, string? status, Action<Voucher> correct)
    {
        Heading = Texts.Format(Strings.VoucherHeading, voucher.Number);
        Date = DateText.Format(voucher.Date);
        Description = voucher.Description;
        Lines = LineRow.For(voucher.Lines, books.Chart);
        Documents = new BookedDocuments(books, voucher.Number);
        CorrectsNote = voucher.CorrectsNumber is { } corrected ? Texts.Format(Strings.CorrectsNote, corrected) : null;
        CorrectedNote = correction is null ? null : Texts.Format(Strings.CorrectedNote, correction.Number);
        Status = status;

        // A voucher can be corrected once.
        CorrectCommand = new RelayCommand(() => correct(voucher), () => correction is null);
    }

    public string Heading { get; }

    public string Date { get; }

    public string Description { get; }

    public IReadOnlyList<LineRow> Lines { get; }

    public BookedDocuments Documents { get; }

    /// <summary>Which voucher this one corrects, if it is a correction.</summary>
    public string? CorrectsNote { get; }

    /// <summary>Which voucher corrects this one, if any.</summary>
    public string? CorrectedNote { get; }

    public string? Status { get; }

    public ICommand CorrectCommand { get; }
}
