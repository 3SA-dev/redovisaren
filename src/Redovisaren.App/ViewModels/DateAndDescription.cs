using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The date and the description of a voucher as the owner types them, with the errors shown next to them. The
/// form for a new voucher and the form for a correction both have them.
/// </summary>
public sealed class DateAndDescription(string date, string description) : ObservableObject
{
    public string Date
    {
        get;
        set => SetProperty(ref field, value);
    } = date;

    public string Description
    {
        get;
        set => SetProperty(ref field, value);
    } = description;

    public string? DateError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string? DescriptionError
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The date as typed, or null while it is not a date.</summary>
    public DateOnly? TypedDate => DateText.TryParse(Date, out var date) ? date : null;

    /// <summary>The description as it is booked, without spaces around it.</summary>
    public string TrimmedDescription => Description.Trim();

    /// <summary>
    /// The date, or null after saying next to the field that it is not a date. The errors from the last
    /// attempt to book go away.
    /// </summary>
    public DateOnly? ReadDate()
    {
        var date = TypedDate;
        DateError = date is null ? Strings.VoucherDateFormatError : null;
        DescriptionError = null;
        return date;
    }

    /// <summary>Shows next to the fields the errors about the date and the description.</summary>
    /// <param name="errors">Why the voucher was not booked.</param>
    /// <param name="year">The fiscal year the voucher was booked in.</param>
    /// <returns>The other errors, which the form shows elsewhere.</returns>
    public IReadOnlyList<VoucherError> ShowErrors(IReadOnlyList<VoucherError> errors, FiscalYear year)
    {
        DateError = MessageFor(VoucherErrorKind.DateOutsideFiscalYear);
        DescriptionError = MessageFor(VoucherErrorKind.MissingDescription);
        return [.. errors.Where(e => e.Kind is not (VoucherErrorKind.DateOutsideFiscalYear or VoucherErrorKind.MissingDescription))];

        string? MessageFor(VoucherErrorKind kind) =>
            errors.Where(e => e.Kind == kind).Select(e => Texts.VoucherError(e, year)).FirstOrDefault();
    }

    /// <summary>Empties the description for the next voucher. The date stays, since vouchers often come several from one day.</summary>
    public void ClearDescription()
    {
        Description = "";
        DateError = DescriptionError = null;
    }

    /// <summary>Writes a description, such as the name of a template, and takes away the error about it.</summary>
    public void FillDescription(string description)
    {
        Description = description;
        DescriptionError = null;
    }

    /// <summary>Says next to the description why one is needed, if it is missing. Returns whether there is one.</summary>
    /// <param name="error">The sentence that says why, such as that the description becomes a template's name.</param>
    public bool RequireDescription(string error)
    {
        DescriptionError = string.IsNullOrWhiteSpace(Description) ? error : null;
        return DescriptionError is null;
    }
}
