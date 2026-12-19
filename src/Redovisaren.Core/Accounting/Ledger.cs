namespace Redovisaren.Core.Accounting;

/// <summary>The outcome of trying to book a voucher: the booked voucher, or why it was refused.</summary>
public sealed record BookingResult
{
    private BookingResult(Voucher? voucher, IReadOnlyList<VoucherError> errors)
    {
        Voucher = voucher;
        Errors = errors;
    }

    public Voucher? Voucher { get; }

    public IReadOnlyList<VoucherError> Errors { get; }

    public bool Succeeded => Voucher is not null;

    internal static BookingResult Booked(Voucher voucher) => new(voucher, []);

    internal static BookingResult Refused(IReadOnlyList<VoucherError> errors) => new(null, errors);
}

/// <summary>The books of one fiscal year, for reading only.</summary>
public interface IReadOnlyLedger
{
    FiscalYear FiscalYear { get; }

    /// <summary>The company's accounts, as they were when the books were read.</summary>
    ChartOfAccounts Chart { get; }

    /// <summary>The booked vouchers, ordered by number.</summary>
    IReadOnlyList<Voucher> Vouchers { get; }

    /// <summary>Ingående balanser, ordered by account number. Accounts without a balance are left out.</summary>
    IReadOnlyDictionary<string, Money> OpeningBalances { get; }

    /// <summary>
    /// The accounts that the opening balances are typed for: every active balance sheet account, and an inactive one
    /// while it keeps a balance. Saving opening balances replaces them all, so a form that leaves out an account with a
    /// balance would drop the balance without showing it.
    /// </summary>
    IReadOnlyList<Account> OpeningBalanceAccounts();

    /// <summary>The voucher with a number, or null if there is none.</summary>
    Voucher? FindVoucher(int number);

    /// <summary>The correction of the voucher with a number, or null while it is not corrected.</summary>
    Voucher? CorrectionOf(int number);

    /// <summary>
    /// The voucher that cancels out the voucher with a number, or null while none does. A correction reverses every line
    /// of the voucher it corrects, so the vouchers of a chain of corrections pair up from the first: the first with the
    /// second, the third with the fourth, and so on. A last voucher left over has no counterpart: it books the first
    /// voucher's lines.
    /// </summary>
    Voucher? CounterpartOf(int number);

    /// <summary>The balance of an account: its opening balance plus debits minus credits of all booked vouchers.</summary>
    Money Balance(string accountNumber);

    /// <summary>The balance of every account that has an opening balance or has been used, ordered by account number.</summary>
    IReadOnlyDictionary<string, Money> Balances();

    /// <summary>
    /// The balance of every account at the start of a day: its opening balance plus debits minus credits of the
    /// vouchers dated before the day. Ordered by account number.
    /// </summary>
    IReadOnlyDictionary<string, Money> BalancesBefore(DateOnly day);
}

/// <summary>
/// The books of one fiscal year: the booked vouchers, in number order. Vouchers can only be added,
/// never changed or removed (CLAUDE.md rule 7).
/// </summary>
public sealed class Ledger : IReadOnlyLedger
{
    private readonly List<Voucher> _vouchers = [];
    private SortedDictionary<string, Money> _openingBalances;

    /// <param name="fiscalYear">The fiscal year the books cover.</param>
    /// <param name="chart">The company's accounts.</param>
    /// <param name="bookedVouchers">Vouchers booked earlier, for example read from disk.</param>
    /// <param name="openingBalances">Ingående balanser: balance sheet accounts at the start of the year.</param>
    /// <exception cref="InvalidBooksException">The earlier vouchers or opening balances break a rule.</exception>
    public Ledger(
        FiscalYear fiscalYear,
        ChartOfAccounts chart,
        IEnumerable<Voucher>? bookedVouchers = null,
        IReadOnlyDictionary<string, Money>? openingBalances = null)
    {
        ArgumentNullException.ThrowIfNull(fiscalYear);
        ArgumentNullException.ThrowIfNull(chart);
        FiscalYear = fiscalYear;
        Chart = chart;

        _openingBalances = WithoutZeros(openingBalances ?? new Dictionary<string, Money>());
        var openingErrors = OpeningBalanceValidator.ValidateRestored(_openingBalances, chart);
        if (openingErrors.Count > 0)
        {
            throw new InvalidBooksException(openingErrors[0]);
        }

        foreach (var voucher in (bookedVouchers ?? []).OrderBy(v => v.Number))
        {
            Restore(voucher);
        }
    }

    public FiscalYear FiscalYear { get; }

    public ChartOfAccounts Chart { get; }

    public IReadOnlyList<Voucher> Vouchers => _vouchers;

    public IReadOnlyDictionary<string, Money> OpeningBalances => _openingBalances;

    public IReadOnlyList<Account> OpeningBalanceAccounts() =>
    [
        .. Chart.Accounts.Where(account => account.IsBalanceSheetAccount && (account.IsActive || _openingBalances.ContainsKey(account.Number))),
    ];

    private int NextNumber => _vouchers.Count + 1;

    /// <summary>Books a draft. On success it gets the next number in sequence.</summary>
    public BookingResult Book(VoucherDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return BookChecked(draft, VoucherValidator.Validate(draft, Chart, FiscalYear), correctsNumber: null);
    }

    /// <summary>
    /// Books a correction: a new voucher that reverses every line of an earlier one. The earlier
    /// voucher stays as it was. A voucher can be corrected once, also when one of its accounts has
    /// been made inactive since.
    /// </summary>
    public BookingResult BookCorrection(int originalNumber, DateOnly date, string description)
    {
        ArgumentNullException.ThrowIfNull(description);
        var original = FindVoucher(originalNumber);
        if (original is null)
        {
            return BookingResult.Refused([new VoucherError(VoucherErrorKind.CorrectedVoucherNotFound)]);
        }

        var reversed = new VoucherDraft(date, description, original.ReversedLines());
        return BookChecked(reversed, VoucherValidator.ValidateCorrection(reversed, Chart, FiscalYear), originalNumber);
    }

    /// <summary>
    /// Replaces the opening balances, for example once the previous year's bokslut is final. A zero
    /// balance is no balance. Not allowed in a locked year. On errors nothing changes.
    /// </summary>
    public IReadOnlyList<OpeningBalanceError> SetOpeningBalances(IReadOnlyDictionary<string, Money> balances)
    {
        ArgumentNullException.ThrowIfNull(balances);
        var withoutZeros = WithoutZeros(balances);
        var errors = OpeningBalanceValidator.Validate(withoutZeros, _openingBalances, Chart, FiscalYear);
        if (errors.Count == 0)
        {
            _openingBalances = withoutZeros;
        }

        return errors;
    }

    public Voucher? FindVoucher(int number) =>
        number >= 1 && number <= _vouchers.Count ? _vouchers[number - 1] : null;

    public Voucher? CorrectionOf(int number) => _vouchers.Find(v => v.CorrectsNumber == number);

    public Voucher? CounterpartOf(int number)
    {
        var voucher = FindVoucher(number);
        if (voucher is null)
        {
            return null;
        }

        // The second, fourth and so on of a chain pair with the voucher they correct, and the others with their correction.
        if (voucher.CorrectsNumber is int corrected && PositionInChain(voucher) % 2 == 1)
        {
            return FindVoucher(corrected);
        }

        return CorrectionOf(number);
    }

    public Money Balance(string accountNumber)
    {
        ArgumentNullException.ThrowIfNull(accountNumber);
        return Balances().GetValueOrDefault(accountNumber);
    }

    public IReadOnlyDictionary<string, Money> Balances() => AddUp(_vouchers);

    public IReadOnlyDictionary<string, Money> BalancesBefore(DateOnly day) => AddUp(_vouchers.Where(v => v.Date < day));

    /// <summary>The opening balance of each account plus the lines of some vouchers, ordered by account number.</summary>
    private SortedDictionary<string, Money> AddUp(IEnumerable<Voucher> vouchers)
    {
        var balances = new SortedDictionary<string, Money>(_openingBalances, ChartOfAccounts.NumberOrder);
        foreach (var line in vouchers.SelectMany(v => v.Lines))
        {
            balances[line.AccountNumber] = balances.GetValueOrDefault(line.AccountNumber) + line.Amount;
        }

        return balances;
    }

    private static SortedDictionary<string, Money> WithoutZeros(IReadOnlyDictionary<string, Money> balances) =>
        new(balances.Where(b => !b.Value.IsZero).ToDictionary(), ChartOfAccounts.NumberOrder);

    /// <summary>How many corrections lead to a voucher from the first voucher of its chain: 0 for one that corrects nothing.</summary>
    private int PositionInChain(Voucher voucher)
    {
        var corrections = 0;
        Voucher? current = voucher;
        while (current?.CorrectsNumber is int corrected)
        {
            corrections++;
            current = FindVoucher(corrected);
        }

        return corrections;
    }

    /// <summary>Books a draft with the next number, unless it breaks a rule.</summary>
    /// <param name="draft">The voucher to book.</param>
    /// <param name="ruleErrors">The rules the draft breaks, from <see cref="VoucherValidator"/>.</param>
    /// <param name="correctsNumber">The voucher it corrects, if it is a correction.</param>
    private BookingResult BookChecked(VoucherDraft draft, IEnumerable<VoucherError> ruleErrors, int? correctsNumber)
    {
        var errors = ruleErrors.Concat(CorrectionErrors(correctsNumber, draft.Lines)).ToList();
        if (errors.Count > 0)
        {
            return BookingResult.Refused(errors);
        }

        var voucher = new Voucher(NextNumber, draft.Date, draft.Description, draft.Lines, correctsNumber);
        _vouchers.Add(voucher);
        return BookingResult.Booked(voucher);
    }

    /// <summary>Adds a voucher booked earlier, after checking the rules that hold for good.</summary>
    private void Restore(Voucher voucher)
    {
        if (voucher.Number != NextNumber)
        {
            throw new InvalidBooksException(voucher.Number, new VoucherError(VoucherErrorKind.NumberOutOfSequence));
        }

        var draft = new VoucherDraft(voucher.Date, voucher.Description, voucher.Lines);
        var errors = VoucherValidator.ValidateRestored(draft, Chart, FiscalYear).Concat(CorrectionErrors(voucher.CorrectsNumber, voucher.Lines)).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidBooksException(voucher.Number, errors[0]);
        }

        _vouchers.Add(voucher);
    }

    /// <summary>
    /// A correction must point to an earlier voucher, a voucher can be corrected only once, and a correction reverses
    /// every line of the voucher it corrects, so that the two cancel out (<see cref="CounterpartOf"/>).
    /// </summary>
    private IEnumerable<VoucherError> CorrectionErrors(int? correctsNumber, IEnumerable<VoucherLine> lines)
    {
        if (correctsNumber is not int number)
        {
            return [];
        }

        var corrected = FindVoucher(number);
        if (corrected is null)
        {
            return [new VoucherError(VoucherErrorKind.CorrectedVoucherNotFound)];
        }

        if (CorrectionOf(number) is not null)
        {
            return [new VoucherError(VoucherErrorKind.VoucherAlreadyCorrected)];
        }

        return lines.SequenceEqual(corrected.ReversedLines())
            ? []
            : [new VoucherError(VoucherErrorKind.CorrectionDoesNotReverse)];
    }
}
