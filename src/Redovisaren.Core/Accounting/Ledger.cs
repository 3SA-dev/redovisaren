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

/// <summary>
/// The books of one fiscal year: the booked vouchers, in number order. Vouchers can only be added,
/// never changed or removed (CLAUDE.md rule 7).
/// </summary>
public sealed class Ledger
{
    private readonly List<Voucher> _vouchers = [];
    private readonly HashSet<int> _correctedNumbers = [];
    private SortedDictionary<string, Money> _openingBalances;

    /// <param name="fiscalYear">The fiscal year the books cover.</param>
    /// <param name="chart">The company's accounts.</param>
    /// <param name="bookedVouchers">Vouchers booked earlier, for example read from disk.</param>
    /// <param name="openingBalances">Ingående balanser: balance sheet accounts at the start of the year.</param>
    /// <exception cref="InvalidOperationException">
    /// The earlier vouchers or opening balances break a rule: numbers with gaps, an unbalanced
    /// voucher, and so on. Books like that must not be used silently.
    /// </exception>
    public Ledger(
        FiscalYear fiscalYear,
        ChartOfAccounts chart,
        IEnumerable<Voucher>? bookedVouchers = null,
        IReadOnlyDictionary<string, Money>? openingBalances = null)
    {
        ArgumentNullException.ThrowIfNull(fiscalYear);
        ArgumentNullException.ThrowIfNull(chart);
        Chart = chart;

        var openingErrors = ValidateOpeningBalances(openingBalances ?? new Dictionary<string, Money>(), chart, lockedYear: false)
            .Where(e => e.Kind != OpeningBalanceErrorKind.InactiveAccount)
            .ToList();
        if (openingErrors.Count > 0)
        {
            throw new InvalidOperationException($"The opening balances break a bookkeeping rule: {openingErrors[0].Kind}.");
        }

        _openingBalances = Copy(openingBalances);

        // Earlier vouchers are checked against an unlocked year, since a locked year still holds
        // the vouchers it was locked with.
        FiscalYear = fiscalYear with { IsLocked = false };
        foreach (var voucher in (bookedVouchers ?? []).OrderBy(v => v.Number))
        {
            if (voucher.Number != _vouchers.Count + 1)
            {
                throw new InvalidOperationException(
                    $"Voucher numbers must run without gaps, but number {voucher.Number} follows {_vouchers.Count}.");
            }

            // An account may have been made inactive after the voucher was booked; that is allowed.
            var draft = new VoucherDraft(voucher.Date, voucher.Description, voucher.Lines);
            var errors = Validate(draft, voucher.CorrectsNumber)
                .Where(e => e.Kind != VoucherErrorKind.InactiveAccount)
                .ToList();
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Voucher {voucher.Number} breaks a bookkeeping rule: {errors[0].Kind}.");
            }

            Add(voucher);
        }

        FiscalYear = fiscalYear;
    }

    public FiscalYear FiscalYear { get; private set; }

    public ChartOfAccounts Chart { get; }

    /// <summary>The booked vouchers, ordered by number.</summary>
    public IReadOnlyList<Voucher> Vouchers => _vouchers;

    /// <summary>Ingående balanser, ordered by account number. Accounts without a balance are left out.</summary>
    public IReadOnlyDictionary<string, Money> OpeningBalances => _openingBalances;

    /// <summary>Books a draft. On success it gets the next number in sequence.</summary>
    public BookingResult Book(VoucherDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var errors = Validate(draft, correctsNumber: null);
        if (errors.Count > 0)
        {
            return BookingResult.Refused(errors);
        }

        var voucher = new Voucher(_vouchers.Count + 1, draft.Date, draft.Description, draft.Lines, correctsNumber: null);
        Add(voucher);
        return BookingResult.Booked(voucher);
    }

    /// <summary>
    /// Books a correction: a new voucher that reverses every line of an earlier one. The earlier
    /// voucher stays as it was. A voucher can be corrected once.
    /// </summary>
    public BookingResult BookCorrection(int originalNumber, DateOnly date, string description)
    {
        ArgumentNullException.ThrowIfNull(description);
        var original = _vouchers.Find(v => v.Number == originalNumber);
        if (original is null)
        {
            return BookingResult.Refused([new VoucherError(VoucherErrorKind.CorrectedVoucherNotFound)]);
        }

        var reversed = original.Lines.Select(l => new VoucherLine(l.AccountNumber, l.Amount.Negate(), l.Vat));
        var draft = new VoucherDraft(date, description, reversed);
        var errors = Validate(draft, originalNumber);
        if (errors.Count > 0)
        {
            return BookingResult.Refused(errors);
        }

        var voucher = new Voucher(_vouchers.Count + 1, draft.Date, draft.Description, draft.Lines, originalNumber);
        Add(voucher);
        return BookingResult.Booked(voucher);
    }

    /// <summary>
    /// Replaces the opening balances, for example once the previous year's bokslut is final. Not
    /// allowed in a locked year. On errors nothing changes.
    /// </summary>
    public IReadOnlyList<OpeningBalanceError> SetOpeningBalances(IReadOnlyDictionary<string, Money> balances)
    {
        ArgumentNullException.ThrowIfNull(balances);
        var errors = ValidateOpeningBalances(balances, Chart, FiscalYear.IsLocked);
        if (errors.Count == 0)
        {
            _openingBalances = Copy(balances);
        }

        return errors;
    }

    /// <summary>Locks the fiscal year. After this no vouchers can be booked in it (CLAUDE.md rule 9).</summary>
    public void Lock() => FiscalYear = FiscalYear with { IsLocked = true };

    /// <summary>The balance of an account: its opening balance plus debits minus credits of all booked vouchers.</summary>
    public Money Balance(string accountNumber)
    {
        ArgumentNullException.ThrowIfNull(accountNumber);
        var movements = _vouchers.SelectMany(v => v.Lines).Where(l => l.AccountNumber == accountNumber).Select(l => l.Amount);
        return _openingBalances.GetValueOrDefault(accountNumber) + Money.Sum(movements);
    }

    /// <summary>The balance of every account that has an opening balance or has been used, ordered by account number.</summary>
    public IReadOnlyDictionary<string, Money> Balances()
    {
        var balances = new SortedDictionary<string, Money>(_openingBalances, StringComparer.Ordinal);
        foreach (var line in _vouchers.SelectMany(v => v.Lines))
        {
            balances[line.AccountNumber] = balances.GetValueOrDefault(line.AccountNumber) + line.Amount;
        }

        return balances;
    }

    private static List<OpeningBalanceError> ValidateOpeningBalances(
        IReadOnlyDictionary<string, Money> balances,
        ChartOfAccounts chart,
        bool lockedYear)
    {
        var errors = new List<OpeningBalanceError>();
        if (lockedYear)
        {
            errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.FiscalYearLocked));
        }

        foreach (var (number, _) in balances)
        {
            if (!chart.TryGet(number, out var account))
            {
                errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.UnknownAccount, number));
            }
            else if (!account.IsBalanceSheetAccount)
            {
                errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.NotABalanceSheetAccount, number));
            }
            else if (!account.IsActive)
            {
                errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.InactiveAccount, number));
            }
        }

        var difference = Money.Sum(balances.Values);
        if (!difference.IsZero)
        {
            errors.Add(new OpeningBalanceError(OpeningBalanceErrorKind.Unbalanced, Difference: difference));
        }

        return errors;
    }

    private static SortedDictionary<string, Money> Copy(IReadOnlyDictionary<string, Money>? balances)
    {
        var copy = new SortedDictionary<string, Money>(StringComparer.Ordinal);
        foreach (var (number, amount) in balances ?? new Dictionary<string, Money>())
        {
            if (!amount.IsZero)
            {
                copy[number] = amount;
            }
        }

        return copy;
    }

    private List<VoucherError> Validate(VoucherDraft draft, int? correctsNumber)
    {
        var errors = VoucherValidator.Validate(draft, Chart, FiscalYear).ToList();
        if (correctsNumber is int number)
        {
            if (!_vouchers.Exists(v => v.Number == number))
            {
                errors.Add(new VoucherError(VoucherErrorKind.CorrectedVoucherNotFound));
            }
            else if (_correctedNumbers.Contains(number))
            {
                errors.Add(new VoucherError(VoucherErrorKind.VoucherAlreadyCorrected));
            }
        }

        return errors;
    }

    private void Add(Voucher voucher)
    {
        _vouchers.Add(voucher);
        if (voucher.CorrectsNumber is int corrected)
        {
            _correctedNumbers.Add(corrected);
        }
    }
}
