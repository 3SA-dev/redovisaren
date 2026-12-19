using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;

namespace Redovisaren.Storage;

/// <summary>
/// One company's books in one SQLite file: settings, accounts, fiscal years, vouchers and the
/// documents behind them. While a file is open no other program can open it.
/// </summary>
/// <remarks>
/// The file is the only copy of the books. Every method reads what it needs from the file, and
/// every change is checked by the core library's rules and then written in one transaction, so
/// nothing in memory can differ from the file. The file itself also refuses changes to booked
/// vouchers (see <see cref="Schema"/>).
/// <para>
/// An open file is used from one thread at a time. Slow work, such as a backup, may run on another
/// thread, but only while nothing else uses the file.
/// </para>
/// </remarks>
public sealed class BookkeepingFile : IDisposable
{
    /// <summary>The file name extension of bookkeeping files.</summary>
    public const string Extension = ".redovisaren";

    // SQLite's primary result codes, from https://sqlite.org/rescode.html.
    private const int SqlitePermission = 3;
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteReadOnly = 8;
    private const int SqliteIoError = 10;
    private const int SqliteFull = 13;
    private const int SqliteCantOpen = 14;

    private readonly SqliteConnection _connection;

    private BookkeepingFile(string path, SqliteConnection connection)
    {
        Path = path;
        _connection = connection;
    }

    public string Path { get; }

    /// <summary>Creates a new bookkeeping file and opens it. Never overwrites an existing file.</summary>
    /// <exception cref="BookkeepingFileException">A file already exists at the path, or no file can be made there.</exception>
    /// <exception cref="ArgumentException">
    /// The settings break a rule. Check them first with <see cref="CompanySettingsValidator"/>.
    /// </exception>
    public static BookkeepingFile Create(string path, CompanySettings settings, IEnumerable<Account> accounts, FiscalYear firstYear)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(firstYear);

        var chart = new ChartOfAccounts(accounts);
        var errors = CompanySettingsValidator.Validate(settings, chart);
        if (errors.Count > 0)
        {
            throw new ArgumentException($"The settings cannot be used: {errors[0].Kind}.", nameof(settings));
        }

        return WriteNewFile(path, () => OpenWith(path, file =>
        {
            file.Lock();
            file.WriteNewBooks(settings, chart, firstYear);
        }));
    }

    /// <summary>Opens a bookkeeping file, reads the settings and checks every rule on the books in it.</summary>
    /// <remarks>
    /// A file from an older version of the program is upgraded to this version, and that version can no longer open
    /// it. A copy in a backup folder is refused, so that a copy that was opened by mistake never takes new bookings. Its
    /// name is that of a copy, so a later backup could remove it together with the bookings.
    /// </remarks>
    /// <exception cref="BookkeepingFileException">
    /// The file is missing, in use, write-protected, not a bookkeeping file, damaged, too new, breaks a rule or is a
    /// backup copy.
    /// </exception>
    public static BookkeepingFile Open(string path) => Opening(path, () =>
    {
        if (System.IO.Path.GetExtension(path).Equals(BackupFolder.Extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.BackupCopy, $"{path} is a backup copy, which is restored instead of opened.");
        }

        return OpenWith(path, file =>
        {
            // Checked first and with reads only, so that a SQLite file from another program keeps its journal mode.
            // Only books that follow every rule are upgraded.
            file.CheckFormat();
            file.Lock();
            file.CheckBooks();
            file.Upgrade();

            // A file made before files had ids and revisions gets them, in a change that gives it an id, since every
            // change gives the file a new revision. An id that the file already has stays.
            var id = file.ReadId();
            if (id is null || file.ReadRevision() is null)
            {
                file.Write(transaction => file.SetId(transaction, id ?? NewId()));
            }
        });
    });

    /// <summary>
    /// Reads what a copy of a bookkeeping file holds, without changing the copy. The copy has to be whole and follow
    /// every rule, as a file that is opened does.
    /// </summary>
    /// <exception cref="BookkeepingFileException">
    /// The copy is missing, in use, cannot be read, is not a bookkeeping file, is damaged, too new or breaks a rule.
    /// </exception>
    public static FileSummary ReadCopy(string path) => ReadWithoutChanging(path, copy =>
    {
        copy.CheckWhole();
        return copy.Summary();
    });

    /// <summary>The revision of a copy, read without changing it, or null when the copy cannot be read or has none.</summary>
    public static string? RevisionOf(string path)
    {
        try
        {
            return ReadWithoutChanging(path, copy =>
            {
                copy.CheckFormat();
                return copy.ReadRevision();
            });
        }
        catch (BookkeepingFileException)
        {
            return null;
        }
    }

    /// <summary>
    /// Makes a new bookkeeping file from a copy, after checking the copy as <see cref="ReadCopy"/> does, and opens
    /// it. The copy is only read, and no file is overwritten.
    /// </summary>
    /// <remarks>
    /// The new file gets an id of its own, so that its backups are kept apart from those of the file that the copy was
    /// made of, which may still be in use, also under the same name. A copy from an older version of the program gives
    /// a file of this version, as <see cref="Open"/> upgrades it.
    /// </remarks>
    /// <exception cref="BookkeepingFileException">
    /// The copy cannot be read or is not whole, or no file can be made at <paramref name="destinationPath"/>.
    /// </exception>
    public static BookkeepingFile Restore(string copyPath, string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ReadWithoutChanging(copyPath, copy =>
        {
            copy.CheckWhole();
            copy.CopyTo(destinationPath, restored => restored.Write(transaction => restored.SetId(transaction, NewId())));
            return true;
        });
        return Open(destinationPath);
    }

    /// <summary>The company settings.</summary>
    public CompanySettings Settings()
    {
        var methods = Query(
            "SELECT name, account_number FROM payment_method ORDER BY position",
            row => new PaymentMethod(row.GetString(0), row.GetString(1)));
        var templates = ReadTemplates();
        var settings = Query(
            "SELECT name, business_id, input_vat_account, output_vat_account FROM company",
            row => new CompanySettings(
                row.GetString(0),
                row.IsDBNull(1) ? null : row.GetString(1),
                new VatAccounts(row.GetString(2), row.GetString(3)),
                methods,
                templates));
        return settings.SingleOrDefault()
            ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no company settings.");
    }

    /// <summary>
    /// The company's accounts. In a copy from before the lines of the bokslut, which is read without being upgraded, no
    /// account has a line.
    /// </summary>
    public ChartOfAccounts Chart()
    {
        var line = FileVersion() < Schema.FirstVersionWithStatementLines ? "NULL" : "statement_line";
        return new(Query(
            $"SELECT number, name, type, is_active, {line} FROM account",
            row => new Account(
                row.GetString(0),
                row.GetString(1),
                ParseEnum<AccountType>(row.GetString(2)),
                row.GetBoolean(3),
                row.IsDBNull(4) ? null : ParseEnum<StatementLine>(row.GetString(4)))));
    }

    /// <summary>
    /// A value that changes with every change to the file. A copy with the same revision as the file holds
    /// everything that the file holds.
    /// </summary>
    /// <remarks>
    /// Each revision is a new random value rather than a count, so that two files that went separate ways, such as
    /// a restored copy and the file it was copied from, never get the same revision for different books.
    /// </remarks>
    public string Revision() =>
        ReadRevision() ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no revision.");

    /// <summary>
    /// The file's id, which every copy of the file has too and which no booking or other change alters. A file that is
    /// restored from a copy gets an id of its own. The backup folder tells the copies of each file apart by the id, also
    /// when two files have the same name.
    /// </summary>
    public string Id() =>
        ReadId() ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no id.");

    /// <summary>What the file holds, in short.</summary>
    public FileSummary Summary()
    {
        var (voucherCount, latestDate) = Query(
            "SELECT count(*), max(date) FROM voucher",
            row => (row.GetInt32(0), row.IsDBNull(1) ? (DateOnly?)null : row.GetFieldValue<DateOnly>(1)))
            .Single();
        var documentCount = Query("SELECT count(*) FROM attachment", row => row.GetInt32(0)).Single();
        return new FileSummary(Settings().CompanyName, FiscalYears(), voucherCount, latestDate, documentCount, ReadRevision());
    }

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

    /// <summary>
    /// Links a document to a voucher that is already booked, for example a receipt found later. A
    /// voucher in a locked year gets no new documents (CLAUDE.md rule 9).
    /// </summary>
    /// <exception cref="ArgumentException">The voucher or the document is unknown, or the document already belongs to the voucher.</exception>
    /// <exception cref="InvalidOperationException">The fiscal year is locked.</exception>
    public void AttachToVoucher(FiscalYear year, int voucherNumber, long attachmentId)
    {
        var (yearId, ledger) = ReadBooks(year);
        if (ledger.FiscalYear.IsLocked)
        {
            throw new InvalidOperationException($"The fiscal year starting {ledger.FiscalYear.Start:yyyy-MM-dd} is locked.");
        }

        if (ledger.FindVoucher(voucherNumber) is null)
        {
            throw new ArgumentException($"There is no voucher {voucherNumber}.", nameof(voucherNumber));
        }

        if (RequireDocument(attachmentId, nameof(attachmentId)).BelongsTo(ledger.FiscalYear, voucherNumber))
        {
            throw new ArgumentException($"Document {attachmentId} already belongs to voucher {voucherNumber}.", nameof(attachmentId));
        }

        Write(transaction => LinkDocument(transaction, yearId, voucherNumber, attachmentId));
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

    /// <summary>Adds an account.</summary>
    /// <exception cref="ArgumentException">An account with the same number already exists.</exception>
    public void AddAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        RequireFreeNumber(Chart(), account);
        Write(transaction => InsertAccount(transaction, account));
    }

    /// <summary>
    /// Whether something is booked on the account in any fiscal year: a voucher line or an opening
    /// balance. A used account keeps its number and type and stays in the chart, so that what is
    /// booked on it keeps its meaning.
    /// </summary>
    public bool IsAccountUsed(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        return Query(
            "SELECT EXISTS (SELECT 1 FROM used_account WHERE account_number = $number)",
            row => row.GetBoolean(0),
            ("$number", number)).Single();
    }

    /// <summary>
    /// Changes an account: its name, whether it is active and its line of the bokslut, and while it is unused also its
    /// number and type. Settings that use the account follow it to its new number. On errors nothing is written.
    /// </summary>
    /// <param name="number">The account's number before the change.</param>
    /// <param name="changed">The account as it should be.</param>
    /// <returns>What the change would break in the company settings: an account they use stays active.</returns>
    /// <exception cref="ArgumentException">There is no such account, or another account has the new number.</exception>
    /// <exception cref="InvalidOperationException">The account is used, and the change would give it another number or type.</exception>
    public IReadOnlyList<SettingsError> UpdateAccount(string number, Account changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        var (chart, existing) = RequireAccount(number);
        RequireFreeNumber(chart, changed, replacing: number);
        if ((changed.Number != number || changed.Type != existing.Type) && IsAccountUsed(number))
        {
            throw new InvalidOperationException($"Account {number} is used, so its number and type cannot change.");
        }

        // The file moves the settings to a new number by itself (see Schema), so a new number cannot
        // break them. They are checked against the changed account under its present number.
        var asChanged = new Account(number, changed.Name, changed.Type, changed.IsActive, changed.Line);
        var chartAfterChange = new ChartOfAccounts(chart.Accounts.Select(a => a.Number == number ? asChanged : a));
        return WriteIfSettingsHold(Settings(), chartAfterChange, transaction => Execute(
            transaction,
            """
            UPDATE account SET number = $new_number, name = $name, type = $type, is_active = $active, statement_line = $line
            WHERE number = $number
            """,
            ("$new_number", changed.Number),
            ("$name", changed.Name),
            ("$type", changed.Type.ToString()),
            ("$active", changed.IsActive),
            ("$line", changed.Line?.ToString()),
            ("$number", number)));
    }

    /// <summary>Removes an unused account, for example one added by mistake. On errors nothing is written.</summary>
    /// <returns>What removing it would break in the company settings: an account they use stays.</returns>
    /// <exception cref="ArgumentException">There is no such account.</exception>
    /// <exception cref="InvalidOperationException">The account is used (see <see cref="IsAccountUsed"/>).</exception>
    public IReadOnlyList<SettingsError> RemoveAccount(string number)
    {
        var (chart, _) = RequireAccount(number);
        if (IsAccountUsed(number))
        {
            throw new InvalidOperationException($"Account {number} is used, so it cannot be removed.");
        }

        var chartAfterChange = new ChartOfAccounts(chart.Accounts.Where(a => a.Number != number));
        return WriteIfSettingsHold(
            Settings(),
            chartAfterChange,
            transaction => Execute(transaction, "DELETE FROM account WHERE number = $number", ("$number", number)));
    }

    /// <summary>Replaces the company settings. On errors nothing is written.</summary>
    public IReadOnlyList<SettingsError> UpdateSettings(CompanySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteIfSettingsHold(settings, Chart(), transaction => ReplaceSettings(transaction, settings));
    }

    /// <summary>
    /// Stores a document in the inbox, if it is a PDF file or a JPEG or PNG image that is not empty and not too
    /// large. Exactly the same document is stored only once; then the existing one is returned, with the vouchers
    /// it belongs to.
    /// </summary>
    /// <param name="fileName">The name of the file the document comes from, whose extension gives its type.</param>
    /// <param name="data">The document's content.</param>
    /// <exception cref="DocumentFileException">The document cannot be attached.</exception>
    public AddAttachmentResult AddAttachment(string fileName, byte[] data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(data);
        var contentType = DocumentFiles.Check(fileName, data.Length);
        var sha256 = DocumentFiles.Fingerprint(data);
        var existing = DocumentWithHash(sha256);
        if (existing is not null)
        {
            return new AddAttachmentResult(existing, AlreadyExisted: true);
        }

        Write(transaction => Execute(
            transaction,
            "INSERT INTO attachment (file_name, content_type, sha256, added_at, data) VALUES ($name, $type, $sha, $now, $data)",
            ("$name", System.IO.Path.GetFileName(fileName)),
            ("$type", contentType),
            ("$sha", sha256),
            ("$now", DateTimeOffset.UtcNow),
            ("$data", data)));
        return new AddAttachmentResult(DocumentWithHash(sha256)!, AlreadyExisted: false);
    }

    /// <summary>Stores a file on the computer in the inbox, as <see cref="AddAttachment"/> does.</summary>
    /// <exception cref="DocumentFileException">The file cannot be read or attached.</exception>
    public AddAttachmentResult AddAttachmentFrom(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return AddAttachment(path, DocumentFiles.Read(path));
    }

    /// <summary>Documents that do not belong to any voucher yet, oldest first.</summary>
    public IReadOnlyList<AttachmentInfo> Inbox() => QueryAttachments("a.id NOT IN (SELECT attachment_id FROM voucher_attachment)");

    /// <summary>The documents of a booked voucher.</summary>
    public IReadOnlyList<AttachmentInfo> AttachmentsOf(FiscalYear year, int voucherNumber) =>
        QueryAttachments(
            "a.id IN (SELECT attachment_id FROM voucher_attachment WHERE fiscal_year_id = $year AND voucher_number = $number)",
            ("$year", StoredYear(year).Id),
            ("$number", voucherNumber));

    public AttachmentInfo? FindAttachment(long id) => QueryAttachments("a.id = $id", ("$id", id)).SingleOrDefault();

    /// <summary>The content of a stored document.</summary>
    public byte[] ReadAttachment(long id) =>
        Query("SELECT data FROM attachment WHERE id = $id", row => row.GetFieldValue<byte[]>(0), ("$id", id)).SingleOrDefault()
        ?? throw new ArgumentException($"There is no document {id}.", nameof(id));

    /// <summary>Removes a document from the inbox. A document that belongs to a voucher cannot be removed.</summary>
    /// <exception cref="ArgumentException">The document is unknown or belongs to a voucher.</exception>
    public void RemoveFromInbox(long id)
    {
        if (!RequireDocument(id, nameof(id)).IsInInbox)
        {
            throw new ArgumentException($"Document {id} belongs to a voucher.", nameof(id));
        }

        Write(transaction => Execute(transaction, "DELETE FROM attachment WHERE id = $id", ("$id", id)));
    }

    /// <summary>
    /// Writes a complete copy of the file to another path, without closing it. The copy is itself a
    /// bookkeeping file that can be opened.
    /// </summary>
    /// <exception cref="BookkeepingFileException">A file already exists at the path, or no file can be made there.</exception>
    public void BackupTo(string destinationPath) => CopyTo(destinationPath, change: _ => { });

    public void Dispose() => _connection.Dispose();

    /// <summary>
    /// Makes a new file where nothing is and lets <paramref name="write"/> write it. A file that is
    /// already there, or that appears after the path was chosen, is never overwritten. If writing
    /// fails, the half-made file is removed if it can be, and the error that made writing fail is the
    /// one reported, a problem with the drive as such.
    /// </summary>
    /// <param name="write">Writes the file, and closes what it opened if it fails.</param>
    private static T WriteNewFile<T>(string path, Func<T> write)
    {
        ClaimNewFile(path);
        try
        {
            return write();
        }
        catch (SqliteException e) when (FileErrorKind(e) is { } kind)
        {
            Files.TryDelete(path);
            throw new BookkeepingFileException(kind, $"{path} could not be written.", e);
        }
        catch
        {
            Files.TryDelete(path);
            throw;
        }
    }

    /// <inheritdoc cref="WriteNewFile{T}"/>
    private static void WriteNewFile(string path, Action write) => WriteNewFile<object?>(path, () =>
    {
        write();
        return null;
    });

    /// <summary>Makes an empty file, so that nothing else can appear at the path while it is written.</summary>
    private static void ClaimNewFile(string path)
    {
        try
        {
            File.Open(path, FileMode.CreateNew).Dispose();
        }
        catch (IOException) when (File.Exists(path))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.AlreadyExists, $"A file already exists at {path}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NoAccess, $"No file can be made at {path}.", e);
        }
    }

    /// <summary>
    /// Writes a complete copy of the file to another path, without closing the file, and lets <paramref name="change"/>
    /// change the copy before the copy is closed. If anything fails, the half-made copy is removed if it can be.
    /// </summary>
    private void CopyTo(string destinationPath, Action<BookkeepingFile> change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        WriteNewFile(destinationPath, () =>
        {
            using var destination = new BookkeepingFile(destinationPath, Connect(destinationPath, SqliteOpenMode.ReadWrite));
            _connection.BackupDatabase(destination._connection);
            change(destination);
        });
    }

    /// <summary>Opens the file at a path and prepares it; if preparing fails, the file is closed again.</summary>
    private static BookkeepingFile OpenWith(string path, Action<BookkeepingFile> prepare)
    {
        var file = new BookkeepingFile(path, Connect(path, SqliteOpenMode.ReadWrite));
        try
        {
            prepare(file);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>Opens a file for reading only, so that nothing can change it, lets <paramref name="read"/> read it and closes it.</summary>
    private static T ReadWithoutChanging<T>(string path, Func<BookkeepingFile, T> read) => Opening(path, () =>
    {
        using var file = new BookkeepingFile(path, Connect(path, SqliteOpenMode.ReadOnly));
        return read(file);
    });

    /// <summary>
    /// Opens a file that exists with <paramref name="open"/>, and turns what SQLite or the core library says about
    /// the file into a <see cref="BookkeepingFileException"/>.
    /// </summary>
    private static T Opening<T>(string path, Func<T> open)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotFound, $"There is no file at {path}.");
        }

        try
        {
            return open();
        }
        catch (SqliteException e) when (FileErrorKind(e) is { } kind)
        {
            throw new BookkeepingFileException(kind, $"{path} cannot be opened.", e);
        }
        catch (Exception e) when (e is SqliteException || IsUnreadable(e))
        {
            // Any other SQLite error: not a SQLite file, a damaged one, or one without a bookkeeping file's
            // tables. Or values that can each be read but not built into books, such as amounts too large
            // to add up, which only a file changed by another program can have.
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{path} is not a bookkeeping file, or it is damaged.", e);
        }
    }

    /// <summary>
    /// What a SQLite error says about the file itself, or null when it is not about the file.
    /// Writing a backup can give an extended result code (526 on Windows when a folder is where
    /// SQLite needs a file), so only its lowest byte, the primary code, is compared.
    /// </summary>
    private static BookkeepingFileErrorKind? FileErrorKind(SqliteException e) => (e.SqliteErrorCode & 0xFF) switch
    {
        SqliteBusy or SqliteLocked => BookkeepingFileErrorKind.InUse,
        SqlitePermission or SqliteReadOnly or SqliteIoError or SqliteFull or SqliteCantOpen => BookkeepingFileErrorKind.NoAccess,
        _ => null,
    };

    /// <summary>Opens a file that exists. SQLite reads an empty file as a new, empty database.</summary>
    private static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            ForeignKeys = true,
            DefaultTimeout = 2,
        }.ToString());
        connection.Open();
        return connection;
    }

    /// <summary>
    /// Reads a value that the file stores by its name. Used in the read function of
    /// <see cref="Query{T}"/>, which reports an unknown name as a damaged file.
    /// </summary>
    private static TEnum ParseEnum<TEnum>(string text)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(text, ignoreCase: false, out var value) && Enum.IsDefined(value)
            ? value
            : throw new FormatException($"Unknown value '{text}' for {typeof(TEnum).Name}.");

    private static VoucherLine ReadLine(SqliteDataReader row)
    {
        var vat = row.IsDBNull(3)
            ? null
            : new VatTag(ParseEnum<VatCode>(row.GetString(3)), row.GetDecimal(4), ParseEnum<VatLineRole>(row.GetString(5)));
        return new VoucherLine(row.GetString(1), new Money(row.GetInt64(2)), vat);
    }

    /// <summary>Checks that the file is a bookkeeping file that this version of the program can read. Only reads.</summary>
    private void CheckFormat()
    {
        if (Query("PRAGMA application_id", row => row.GetInt64(0)).Single() != Schema.ApplicationId)
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{Path} is not a bookkeeping file.");
        }

        var version = FileVersion();
        if (version > Schema.Version)
        {
            throw new BookkeepingFileException(
                BookkeepingFileErrorKind.NewerVersion,
                $"{Path} was written by a newer version of the program (file version {version}).");
        }

        if (version < Schema.OldestVersion)
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{Path} has an unknown file version {version}.");
        }
    }

    /// <summary>The version of the file's tables (see <see cref="Schema.Version"/>).</summary>
    private long FileVersion() => Query("PRAGMA user_version", row => row.GetInt64(0)).Single();

    /// <summary>
    /// Brings the tables of a file from an older version of the program up to this version, in one change. That
    /// version can no longer open the file afterwards, since the file is newer than the version knows.
    /// </summary>
    private void Upgrade()
    {
        var version = FileVersion();
        if (version < Schema.Version)
        {
            Write(transaction => UpgradeTables(transaction, version));
        }
    }

    /// <summary>Takes the tables from a version to this version, through the steps in <see cref="Schema.Upgrades"/> after it.</summary>
    private void UpgradeTables(SqliteTransaction transaction, long version)
    {
        foreach (var step in Schema.Upgrades.Skip((int)(version - Schema.OldestVersion)))
        {
            Execute(transaction, step);
        }

        Execute(transaction, $"PRAGMA user_version = {Schema.Version}");
    }

    /// <summary>
    /// Reads the settings and the books, which checks that they can be read, and checks the books of each fiscal
    /// year against every bookkeeping rule. Only reads.
    /// </summary>
    private void CheckBooks()
    {
        _ = Settings();
        foreach (var year in FiscalYears())
        {
            ReadBooks(year);
        }
    }

    /// <summary>
    /// Checks that the file is a bookkeeping file that this version of the program can read, that SQLite finds every
    /// page of it whole, and that its books follow every rule. Only reads.
    /// </summary>
    private void CheckWhole()
    {
        CheckFormat();
        var problems = Query("PRAGMA integrity_check", row => row.GetString(0));
        if (problems is not ["ok"])
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{Path} is damaged: {problems[0]}");
        }

        CheckBooks();
    }

    /// <summary>
    /// Takes the file's lock, which the connection keeps until it is closed, so that no other program
    /// can read or change the file in the meantime.
    /// </summary>
    private void Lock()
    {
        // The change that is rolled back checks that the file can be written, and its folder too, where
        // SQLite keeps the journal. Otherwise a write-protected file would open for reading only, and
        // SQLite would say so only at the first booking.
        Execute(
            transaction: null,
            $"""
            PRAGMA locking_mode = EXCLUSIVE;
            PRAGMA journal_mode = DELETE;
            PRAGMA synchronous = FULL;
            BEGIN EXCLUSIVE;
            PRAGMA user_version = {Schema.Version};
            ROLLBACK;
            """);
    }

    private void WriteNewBooks(CompanySettings settings, ChartOfAccounts chart, FiscalYear firstYear) => Write(transaction =>
    {
        Execute(transaction, Schema.CreateTables);
        UpgradeTables(transaction, Schema.OldestVersion);
        Execute(transaction, $"PRAGMA application_id = {Schema.ApplicationId}");
        Execute(transaction, "INSERT INTO file_info (key, value) VALUES ('created_at', $now)", ("$now", DateTimeOffset.UtcNow));
        SetId(transaction, NewId());
        foreach (var account in chart.Accounts)
        {
            InsertAccount(transaction, account);
        }

        ReplaceSettings(transaction, settings);
        Execute(
            transaction,
            "INSERT INTO fiscal_year (start_date, end_date, is_locked) VALUES ($start, $end, $locked)",
            ("$start", firstYear.Start),
            ("$end", firstYear.End),
            ("$locked", firstYear.IsLocked));
    });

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

    /// <summary>
    /// The templates, in the order they were saved. A file from before templates has none: until it is upgraded when it
    /// is opened, and for good when it is a copy that is only read.
    /// </summary>
    private List<EntryTemplate> ReadTemplates()
    {
        if (FileVersion() < Schema.FirstVersionWithTemplates)
        {
            return [];
        }

        return Query(
            """
            SELECT name, account_number, counter_account_number, vat_code, vat_rate_kind, amount_cents
            FROM entry_template ORDER BY position
            """,
            row => new EntryTemplate(
                row.GetString(0),
                row.GetString(1),
                row.GetString(2),
                ParseEnum<VatCode>(row.GetString(3)),
                ParseEnum<VatRateKind>(row.GetString(4)),
                row.IsDBNull(5) ? null : new Money(row.GetInt64(5))));
    }

    private AttachmentInfo? DocumentWithHash(string sha256) =>
        QueryAttachments("a.sha256 = $sha", ("$sha", sha256)).SingleOrDefault();

    /// <summary>The documents that meet a condition, oldest first, each with the vouchers it belongs to.</summary>
    /// <param name="condition">A condition on the documents, which the queries call <c>a</c>.</param>
    private List<AttachmentInfo> QueryAttachments(string condition, params (string Name, object? Value)[] parameters)
    {
        var vouchers = Query(
            $"""
            SELECT va.attachment_id, fy.start_date, va.voucher_number
            FROM voucher_attachment va
            JOIN fiscal_year fy ON fy.id = va.fiscal_year_id
            WHERE va.attachment_id IN (SELECT a.id FROM attachment a WHERE {condition})
            ORDER BY fy.start_date, va.voucher_number
            """,
            row => (DocumentId: row.GetInt64(0), Voucher: new VoucherReference(row.GetFieldValue<DateOnly>(1), row.GetInt32(2))),
            parameters)
            .ToLookup(link => link.DocumentId, link => link.Voucher);

        return Query(
            $"""
            SELECT a.id, a.file_name, a.content_type, a.sha256, length(a.data), a.added_at
            FROM attachment a
            WHERE {condition}
            ORDER BY a.id
            """,
            row => new AttachmentInfo(
                row.GetInt64(0),
                row.GetString(1),
                row.GetString(2),
                row.GetString(3),
                row.GetInt64(4),
                row.GetDateTimeOffset(5),
                [.. vouchers[row.GetInt64(0)]]),
            parameters);
    }

    private AttachmentInfo RequireDocument(long id, string parameterName) =>
        FindAttachment(id) ?? throw new ArgumentException($"There is no document {id}.", parameterName);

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

    private void LinkDocument(SqliteTransaction transaction, long yearId, int voucherNumber, long attachmentId) => Execute(
        transaction,
        "INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES ($year, $number, $id)",
        ("$year", yearId),
        ("$number", voucherNumber),
        ("$id", attachmentId));

    private void InsertAccount(SqliteTransaction transaction, Account account) => Execute(
        transaction,
        "INSERT INTO account (number, name, type, is_active, statement_line) VALUES ($number, $name, $type, $active, $line)",
        ("$number", account.Number),
        ("$name", account.Name),
        ("$type", account.Type.ToString()),
        ("$active", account.IsActive),
        ("$line", account.Line?.ToString()));

    private void ReplaceSettings(SqliteTransaction transaction, CompanySettings settings)
    {
        Execute(transaction, "DELETE FROM entry_template; DELETE FROM payment_method; DELETE FROM company;");
        Execute(
            transaction,
            "INSERT INTO company (id, name, business_id, input_vat_account, output_vat_account) VALUES (1, $name, $business, $input, $output)",
            ("$name", settings.CompanyName),
            ("$business", settings.BusinessId),
            ("$input", settings.Vat.InputVatAccount),
            ("$output", settings.Vat.OutputVatAccount));
        for (var i = 0; i < settings.PaymentMethods.Count; i++)
        {
            Execute(
                transaction,
                "INSERT INTO payment_method (position, name, account_number) VALUES ($position, $name, $account)",
                ("$position", i),
                ("$name", settings.PaymentMethods[i].Name),
                ("$account", settings.PaymentMethods[i].AccountNumber));
        }

        for (var i = 0; i < settings.Templates.Count; i++)
        {
            InsertTemplate(transaction, i, settings.Templates[i]);
        }
    }

    private void InsertTemplate(SqliteTransaction transaction, int position, EntryTemplate template) => Execute(
        transaction,
        """
        INSERT INTO entry_template (position, name, account_number, counter_account_number, vat_code, vat_rate_kind, amount_cents)
        VALUES ($position, $name, $account, $counter_account, $code, $kind, $amount)
        """,
        ("$position", position),
        ("$name", template.Name),
        ("$account", template.AccountNumber),
        ("$counter_account", template.CounterAccountNumber),
        ("$code", template.VatCode.ToString()),
        ("$kind", template.RateKind.ToString()),
        ("$amount", template.Amount?.Cents));

    /// <summary>Makes sure that no other account in the chart has the number of <paramref name="account"/>.</summary>
    /// <param name="replacing">The account that is being changed, which may keep its number.</param>
    /// <exception cref="ArgumentException">Another account has the number.</exception>
    private static void RequireFreeNumber(ChartOfAccounts chart, Account account, string? replacing = null)
    {
        if (chart.CheckAccount(account.Number, account.Name, replacing).Contains(AccountErrorKind.NumberInUse))
        {
            throw new ArgumentException($"Account {account.Number} already exists.", nameof(account));
        }
    }

    /// <summary>The chart, and the account in it with a number.</summary>
    /// <exception cref="ArgumentException">There is no such account.</exception>
    private (ChartOfAccounts Chart, Account Account) RequireAccount(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        var chart = Chart();
        return chart.TryGet(number, out var account)
            ? (chart, account)
            : throw new ArgumentException($"There is no account {number}.", nameof(number));
    }

    /// <summary>
    /// Makes a change if the company settings still follow the rules afterwards, with the chart as it
    /// will be. Returns what the change would break.
    /// </summary>
    private IReadOnlyList<SettingsError> WriteIfSettingsHold(CompanySettings settings, ChartOfAccounts chart, Action<SqliteTransaction> change)
    {
        var errors = CompanySettingsValidator.Validate(settings, chart);
        if (errors.Count == 0)
        {
            Write(change);
        }

        return errors;
    }

    /// <summary>
    /// Makes a change in one transaction: either all of it is written, or none of it. The file gets a new
    /// revision in the same transaction.
    /// </summary>
    private void Write(Action<SqliteTransaction> change)
    {
        using var transaction = _connection.BeginTransaction();
        change(transaction);
        WriteInfo(transaction, "revision", Guid.NewGuid().ToString("N"));
        transaction.Commit();
    }

    /// <summary>The file's revision, or null in a file made before files had revisions.</summary>
    private string? ReadRevision() => ReadInfo("revision");

    /// <summary>The file's id, or null in a file made before files had ids.</summary>
    private string? ReadId() => ReadInfo("id");

    private void SetId(SqliteTransaction transaction, string id) => WriteInfo(transaction, "id", id);

    /// <summary>
    /// A new id for a file: eight random hexadecimal digits. The id is part of the name of every copy of the file, so it
    /// is short, but still long enough that two of the owner's files never get the same one.
    /// </summary>
    private static string NewId() => RandomNumberGenerator.GetHexString(8, lowercase: true);

    /// <summary>A value about the file itself, or null when the file has none.</summary>
    private string? ReadInfo(string key) =>
        Query("SELECT value FROM file_info WHERE key = $key", row => row.GetString(0), ("$key", key)).SingleOrDefault();

    /// <summary>Sets a value about the file itself.</summary>
    private void WriteInfo(SqliteTransaction transaction, string key, string value) => Execute(
        transaction,
        "INSERT INTO file_info (key, value) VALUES ($key, $value) ON CONFLICT (key) DO UPDATE SET value = excluded.value",
        ("$key", key),
        ("$value", value));

    private void Execute(SqliteTransaction? transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, transaction, parameters);
        command.RunAll();
    }

    /// <summary>Runs a query and turns each row into a value.</summary>
    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, transaction: null, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(ReadRow(reader, read));
        }

        return rows;
    }

    /// <summary>Turns a row into a value, whenever the file is read.</summary>
    private T ReadRow<T>(SqliteDataReader row, Func<SqliteDataReader, T> read)
    {
        try
        {
            return read(row);
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{Path} holds a value that cannot be read.", e);
        }
    }

    /// <summary>
    /// Whether SQLite or the core library's types refused a value from the file. A bookkeeping file
    /// never has such values, so the file is damaged or was changed by another program.
    /// </summary>
    private static bool IsUnreadable(Exception e) =>
        e is FormatException or InvalidCastException or OverflowException or ArgumentException or InvalidOperationException;

    private SqliteCommand Command(string sql, SqliteTransaction? transaction, (string Name, object? Value)[] parameters)
    {
        var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
