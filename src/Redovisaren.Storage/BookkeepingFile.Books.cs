using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;

namespace Redovisaren.Storage;

// Fiscal years, vouchers and opening balances.
public sealed partial class BookkeepingFile
{
    /// <summary>The fiscal years in the file, oldest first.</summary>
    public IReadOnlyList<FiscalYear> FiscalYears() => [.. StoredYears().Select(y => y.Year)];

    /// <summary>
    /// The fiscal year that vouchers are booked in now: the newest. Until the program can add a year, it is the only
    /// one.
    /// </summary>
    public FiscalYear CurrentFiscalYear() => FiscalYears()[^1];

    /// <summary>The books of a fiscal year, as they are in the file now.</summary>
    /// <exception cref="ArgumentException">The file has no such fiscal year.</exception>
    public IReadOnlyLedger Ledger(FiscalYear year) => ReadBooks(year).Ledger;

    /// <summary>
    /// Books a voucher and links its documents to it, from the inbox or ones that already belong to
    /// other vouchers. On refusal nothing is written.
    /// </summary>
    /// <param name="attachmentIds">The voucher's underlag: at least one document (CLAUDE.md rule 8).</param>
    /// <exception cref="ArgumentException">No document is given, or a document is unknown.</exception>
    public BookingResult Book(FiscalYear year, VoucherDraft draft, IEnumerable<long> attachmentIds)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(attachmentIds);
        List<long> documents = [.. attachmentIds.Distinct()];

        // Checked here rather than by a trigger, since the links are written after the voucher. They can never be
        // removed, so a voucher booked with a document keeps one.
        if (documents.Count == 0)
        {
            throw new ArgumentException("A voucher is booked with at least one document as its underlag.", nameof(attachmentIds));
        }

        foreach (var id in documents)
        {
            RequireDocument(id, nameof(attachmentIds));
        }

        var (yearId, ledger) = ReadBooks(year);
        return SaveIfBooked(yearId, ledger.Book(draft), documents);
    }

    /// <summary>
    /// Books a correction that reverses an earlier voucher. On refusal nothing is written. The correction is the
    /// company's own verification and refers to the voucher it corrects, so it links no documents (docs/regler.md).
    /// </summary>
    public BookingResult BookCorrection(FiscalYear year, int originalNumber, DateOnly date, string description)
    {
        var (yearId, ledger) = ReadBooks(year);
        return SaveIfBooked(yearId, ledger.BookCorrection(originalNumber, date, description), []);
    }

    /// <summary>Replaces the opening balances of a fiscal year. On errors nothing is written.</summary>
    public IReadOnlyList<OpeningBalanceError> SetOpeningBalances(FiscalYear year, IReadOnlyDictionary<string, Money> balances)
    {
        var (yearId, ledger) = ReadBooks(year);
        var errors = ledger.SetOpeningBalances(balances);
        if (errors.Count == 0)
        {
            Write(transaction =>
            {
                Execute(transaction, "DELETE FROM opening_balance WHERE fiscal_year_id = $year", ("$year", yearId));
                foreach (var (account, amount) in ledger.OpeningBalances)
                {
                    Execute(
                        transaction,
                        "INSERT INTO opening_balance (fiscal_year_id, account_number, amount_cents) VALUES ($year, $account, $amount)",
                        ("$year", yearId),
                        ("$account", account),
                        ("$amount", amount.Cents));
                }
            });
        }

        return errors;
    }

    /// <summary>Locks a fiscal year for good. After this nothing can be booked in it.</summary>
    public void LockFiscalYear(FiscalYear year)
    {
        var yearId = StoredYear(year).Id;
        Write(transaction => Execute(transaction, "UPDATE fiscal_year SET is_locked = 1 WHERE id = $year", ("$year", yearId)));
    }

    private static VoucherLine ReadLine(SqliteDataReader row)
    {
        var vat = row.IsDBNull(3)
            ? null
            : new VatTag(ParseEnum<VatCode>(row.GetString(3)), row.GetDecimal(4), ParseEnum<VatLineRole>(row.GetString(5)));
        return new VoucherLine(row.GetString(1), new Money(row.GetInt64(2)), vat);
    }

    private List<(long Id, FiscalYear Year)> StoredYears() => Query(
        "SELECT id, start_date, end_date, is_locked FROM fiscal_year ORDER BY start_date",
        row => (row.GetInt64(0), new FiscalYear(row.GetFieldValue<DateOnly>(1), row.GetFieldValue<DateOnly>(2), row.GetBoolean(3))));

    /// <summary>The fiscal year in the file that starts on the same day as <paramref name="year"/>.</summary>
    private (long Id, FiscalYear Year) StoredYear(FiscalYear year)
    {
        ArgumentNullException.ThrowIfNull(year);
        var stored = StoredYears().Find(y => y.Year.Start == year.Start);
        return stored.Year is null
            ? throw new ArgumentException($"The file has no fiscal year starting {year.Start:yyyy-MM-dd}.", nameof(year))
            : stored;
    }

    /// <summary>A fiscal year's books, read from the file and checked by the core rules.</summary>
    private (long YearId, Ledger Ledger) ReadBooks(FiscalYear year)
    {
        var (id, stored) = StoredYear(year);
        try
        {
            return (id, new Ledger(stored, Chart(), ReadVouchers(id), ReadOpeningBalances(id)));
        }
        catch (InvalidBooksException e)
        {
            throw new BookkeepingFileException(
                $"The books for the fiscal year starting {stored.Start:yyyy-MM-dd} break a bookkeeping rule.",
                e);
        }
    }

    private List<Voucher> ReadVouchers(long yearId)
    {
        var lines = Query(
            """
            SELECT voucher_number, account_number, amount_cents, vat_code, vat_percent, vat_role
            FROM voucher_line WHERE fiscal_year_id = $year ORDER BY voucher_number, line_number
            """,
            row => (Number: row.GetInt32(0), Line: ReadLine(row)),
            ("$year", yearId))
            .ToLookup(l => l.Number, l => l.Line);

        return Query(
            "SELECT number, date, description, corrects_number FROM voucher WHERE fiscal_year_id = $year ORDER BY number",
            row => Voucher.Restore(
                row.GetInt32(0),
                row.GetFieldValue<DateOnly>(1),
                row.GetString(2),
                lines[row.GetInt32(0)],
                row.IsDBNull(3) ? null : row.GetInt32(3)),
            ("$year", yearId));
    }

    private Dictionary<string, Money> ReadOpeningBalances(long yearId) => Query(
        "SELECT account_number, amount_cents FROM opening_balance WHERE fiscal_year_id = $year",
        row => (Account: row.GetString(0), Amount: new Money(row.GetInt64(1))),
        ("$year", yearId))
        .ToDictionary(b => b.Account, b => b.Amount);

    /// <summary>Writes the voucher if the core rules accepted it. Returns the result either way.</summary>
    private BookingResult SaveIfBooked(long yearId, BookingResult result, IEnumerable<long> documentIds)
    {
        if (result.Voucher is Voucher voucher)
        {
            Write(transaction => InsertVoucher(transaction, yearId, voucher, documentIds));
        }

        return result;
    }

    /// <summary>Writes a voucher that the core rules accepted, with its lines and documents.</summary>
    private void InsertVoucher(SqliteTransaction transaction, long yearId, Voucher voucher, IEnumerable<long> documentIds)
    {
        // The lines go first: once the voucher row is written, the file accepts no more lines for it.
        for (var i = 0; i < voucher.Lines.Count; i++)
        {
            var line = voucher.Lines[i];
            Execute(
                transaction,
                """
                INSERT INTO voucher_line (fiscal_year_id, voucher_number, line_number, account_number, amount_cents, vat_code, vat_percent, vat_role)
                VALUES ($year, $number, $line, $account, $amount, $code, $percent, $role)
                """,
                ("$year", yearId),
                ("$number", voucher.Number),
                ("$line", i + 1),
                ("$account", line.AccountNumber),
                ("$amount", line.Amount.Cents),
                ("$code", line.Vat?.Code.ToString()),
                ("$percent", line.Vat?.Percent),
                ("$role", line.Vat?.Role.ToString()));
        }

        Execute(
            transaction,
            """
            INSERT INTO voucher (fiscal_year_id, number, date, description, corrects_number, booked_at)
            VALUES ($year, $number, $date, $description, $corrects, $now)
            """,
            ("$year", yearId),
            ("$number", voucher.Number),
            ("$date", voucher.Date),
            ("$description", voucher.Description),
            ("$corrects", voucher.CorrectsNumber),
            ("$now", DateTimeOffset.UtcNow));

        foreach (var id in documentIds)
        {
            LinkDocument(transaction, yearId, voucher.Number, id);
        }
    }
}
