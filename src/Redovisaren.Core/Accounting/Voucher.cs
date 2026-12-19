namespace Redovisaren.Core.Accounting;

/// <summary>
/// A voucher that is not booked yet. It can be changed freely; it gets a number when it is booked.
/// </summary>
public sealed record VoucherDraft
{
    public VoucherDraft(DateOnly date, string description, IEnumerable<VoucherLine> lines)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(lines);
        Date = date;
        Description = description;
        Lines = [.. lines];
    }

    public DateOnly Date { get; }

    public string Description { get; }

    public IReadOnlyList<VoucherLine> Lines { get; }
}

/// <summary>
/// A booked voucher (verifikation). It is immutable: an error is corrected with a new voucher
/// that refers to this one (CLAUDE.md rule 7).
/// </summary>
public sealed record Voucher
{
    internal Voucher(int number, DateOnly date, string description, IReadOnlyList<VoucherLine> lines, int? correctsNumber)
    {
        Number = number;
        Date = date;
        Description = description;
        Lines = lines;
        CorrectsNumber = correctsNumber;
    }

    /// <summary>The voucher number. Numbers run 1, 2, 3 ... without gaps within a fiscal year.</summary>
    public int Number { get; }

    public DateOnly Date { get; }

    public string Description { get; }

    public IReadOnlyList<VoucherLine> Lines { get; }

    /// <summary>For a correction voucher, the number of the voucher it corrects.</summary>
    public int? CorrectsNumber { get; }

    /// <summary>The voucher's amount, as a list of vouchers shows it: the sum of its debits, which is also the sum of its credits.</summary>
    public Money Total => DebitCredit.Sum(Lines.Select(l => l.Amount)).Debit;

    /// <summary>
    /// The lines of a correction: every line again, in the same order, with the opposite amount and the same VAT facts.
    /// Books read back are refused when a correction has other lines, so a change here would lock out every file that
    /// holds a correction.
    /// </summary>
    public IEnumerable<VoucherLine> ReversedLines() => Lines.Select(l => new VoucherLine(l.AccountNumber, -l.Amount, l.Vat));

    /// <summary>
    /// The date that a correction of the voucher gets unless the owner gives another: the voucher's own date. An error in
    /// a VAT return is corrected for the tax period it is in, so the correction then lands in the same period as the
    /// error (docs/regler.md, Rättelse av fel i momsdeklarationen).
    /// </summary>
    public DateOnly CorrectionDate => Date;

    /// <summary>
    /// Recreates a voucher that was booked earlier, for example when the books are read from disk.
    /// The ledger checks it again before accepting it.
    /// </summary>
    public static Voucher Restore(int number, DateOnly date, string description, IEnumerable<VoucherLine> lines, int? correctsNumber)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(lines);
        return new Voucher(number, date, description, [.. lines], correctsNumber);
    }
}
