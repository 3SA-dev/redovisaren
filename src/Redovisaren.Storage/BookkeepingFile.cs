using System.Globalization;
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
/// Every change goes through the core library's rules first and is then written in one
/// transaction. The file itself also refuses changes to booked vouchers (see <see cref="Schema"/>).
/// </remarks>
public sealed class BookkeepingFile : IDisposable
{
    /// <summary>The file name extension of bookkeeping files.</summary>
    public const string Extension = ".redovisaren";

    private const string DateFormat = "yyyy-MM-dd";
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteCorrupt = 11;
    private const int SqliteNotADatabase = 26;

    private readonly SqliteConnection _connection;
    private readonly TimeProvider _clock;
    private readonly Dictionary<DateOnly, long> _yearIds = [];
    private readonly Dictionary<DateOnly, Ledger> _ledgers = [];
    private ChartOfAccounts _chart = new([]);
    private CompanySettings _settings = new(string.Empty, null, new VatAccounts(string.Empty, string.Empty), []);

    private BookkeepingFile(string path, SqliteConnection connection, TimeProvider clock)
    {
        Path = path;
        _connection = connection;
        _clock = clock;
    }

    public string Path { get; }

    public CompanySettings Settings => _settings;

    public ChartOfAccounts Chart => _chart;

    /// <summary>The fiscal years in the file, oldest first.</summary>
    public IReadOnlyList<FiscalYear> FiscalYears => [.. _ledgers.Values.Select(l => l.FiscalYear).OrderBy(y => y.Start)];

    /// <summary>Creates a new bookkeeping file. Never overwrites an existing file.</summary>
    /// <exception cref="BookkeepingFileException">A file already exists at the path.</exception>
    /// <exception cref="ArgumentException">The settings refer to accounts that are not in the list.</exception>
    public static BookkeepingFile Create(
        string path,
        CompanySettings settings,
        IEnumerable<Account> accounts,
        FiscalYear firstYear,
        TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(firstYear);

        var accountList = accounts.ToList();
        var chart = new ChartOfAccounts(accountList);
        var errors = CompanySettingsValidator.Validate(settings, chart);
        if (errors.Count > 0)
        {
            throw new ArgumentException($"The settings cannot be used: {errors[0].Kind}.", nameof(settings));
        }

        if (File.Exists(path))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.AlreadyExists, $"A file already exists at {path}.");
        }

        clock ??= TimeProvider.System;
        var connection = Connect(path, create: true);
        try
        {
            Execute(connection, "PRAGMA journal_mode = DELETE; PRAGMA synchronous = FULL;");
            using (var transaction = connection.BeginTransaction())
            {
                Execute(connection, Schema.CreateTables, transaction);
                Execute(connection, $"PRAGMA application_id = {Schema.ApplicationId}; PRAGMA user_version = {Schema.Version};", transaction);
                Execute(connection, "INSERT INTO file_info (key, value) VALUES ('created_at', $now)", transaction, ("$now", Timestamp(clock)));
                foreach (var account in accountList)
                {
                    InsertAccount(connection, transaction, account);
                }

                WriteSettings(connection, transaction, settings);
                Execute(
                    connection,
                    "INSERT INTO fiscal_year (start_date, end_date, is_locked) VALUES ($start, $end, $locked)",
                    transaction,
                    ("$start", ToText(firstYear.Start)),
                    ("$end", ToText(firstYear.End)),
                    ("$locked", firstYear.IsLocked ? 1 : 0));
                transaction.Commit();
            }

            var file = new BookkeepingFile(path, connection, clock);
            file.Load();
            return file;
        }
        catch
        {
            connection.Dispose();
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            throw;
        }
    }

    /// <summary>Opens a bookkeeping file and checks every rule on the books in it.</summary>
    /// <exception cref="BookkeepingFileException">The file is missing, in use, not a bookkeeping file, too new or breaks a rule.</exception>
    public static BookkeepingFile Open(string path, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotFound, $"There is no file at {path}.");
        }

        var connection = Connect(path, create: false);
        try
        {
            var applicationId = Scalar<long>(connection, "PRAGMA application_id");
            if (applicationId != Schema.ApplicationId)
            {
                throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{path} is not a bookkeeping file.");
            }

            var version = Scalar<long>(connection, "PRAGMA user_version");
            if (version > Schema.Version)
            {
                throw new BookkeepingFileException(
                    BookkeepingFileErrorKind.NewerVersion,
                    $"{path} was written by a newer version of the program (file version {version}).");
            }

            // The first write takes the exclusive lock, which this connection then keeps.
            Execute(connection, "PRAGMA journal_mode = DELETE; PRAGMA synchronous = FULL;");
            Execute(
                connection,
                "INSERT INTO file_info (key, value) VALUES ('last_opened_at', $now) ON CONFLICT (key) DO UPDATE SET value = excluded.value",
                parameters: ("$now", Timestamp(clock ?? TimeProvider.System)));

            var file = new BookkeepingFile(path, connection, clock ?? TimeProvider.System);
            file.Load();
            return file;
        }
        catch (SqliteException e) when (e.SqliteErrorCode is SqliteBusy or SqliteLocked)
        {
            connection.Dispose();
            throw new BookkeepingFileException(BookkeepingFileErrorKind.InUse, $"{path} is open in another program.", e);
        }
        catch (SqliteException e) when (e.SqliteErrorCode is SqliteNotADatabase or SqliteCorrupt)
        {
            connection.Dispose();
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{path} is not a bookkeeping file.", e);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>The books of a fiscal year.</summary>
    public Ledger Ledger(FiscalYear year) => _ledgers[Key(year)];

    /// <summary>
    /// Books a voucher and links documents from the inbox to it. On refusal nothing is written.
    /// </summary>
    /// <exception cref="ArgumentException">A document is unknown or already belongs to a voucher.</exception>
    public BookingResult Book(FiscalYear year, VoucherDraft draft, IReadOnlyCollection<long>? attachmentIds = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        attachmentIds ??= [];
        foreach (var id in attachmentIds)
        {
            var attachment = FindAttachment(id) ?? throw new ArgumentException($"There is no document {id}.", nameof(attachmentIds));
            if (attachment.Voucher is not null)
            {
                throw new ArgumentException($"Document {id} already belongs to a voucher.", nameof(attachmentIds));
            }
        }

        var ledger = Ledger(year);
        var result = ledger.Book(draft);
        if (result.Succeeded)
        {
            Persist(year, result.Voucher!, attachmentIds);
        }

        return result;
    }

    /// <summary>Books a correction that reverses an earlier voucher. On refusal nothing is written.</summary>
    public BookingResult BookCorrection(FiscalYear year, int originalNumber, DateOnly date, string description)
    {
        var result = Ledger(year).BookCorrection(originalNumber, date, description);
        if (result.Succeeded)
        {
            Persist(year, result.Voucher!, []);
        }

        return result;
    }

    /// <summary>Links a document to a voucher that is already booked, for example a receipt found later.</summary>
    public void AttachToVoucher(FiscalYear year, int voucherNumber, long attachmentId)
    {
        if (!Ledger(year).Vouchers.Any(v => v.Number == voucherNumber))
        {
            throw new ArgumentException($"There is no voucher {voucherNumber}.", nameof(voucherNumber));
        }

        Execute(
            _connection,
            "INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES ($year, $number, $id)",
            parameters: [("$year", _yearIds[Key(year)]), ("$number", voucherNumber), ("$id", attachmentId)]);
    }

    /// <summary>Replaces the opening balances of a fiscal year. On errors nothing changes.</summary>
    public IReadOnlyList<OpeningBalanceError> SetOpeningBalances(FiscalYear year, IReadOnlyDictionary<string, Money> balances)
    {
        var ledger = Ledger(year);
        var previous = ledger.OpeningBalances.ToDictionary();
        var errors = ledger.SetOpeningBalances(balances);
        if (errors.Count > 0)
        {
            return errors;
        }

        try
        {
            using var transaction = _connection.BeginTransaction();
            var yearId = _yearIds[Key(year)];
            Execute(_connection, "DELETE FROM opening_balance WHERE fiscal_year_id = $year", transaction, ("$year", yearId));
            foreach (var (account, amount) in ledger.OpeningBalances)
            {
                Execute(
                    _connection,
                    "INSERT INTO opening_balance (fiscal_year_id, account_number, amount_cents) VALUES ($year, $account, $amount)",
                    transaction,
                    ("$year", yearId),
                    ("$account", account),
                    ("$amount", amount.Cents));
            }

            transaction.Commit();
        }
        catch
        {
            ledger.SetOpeningBalances(previous);
            throw;
        }

        return errors;
    }

    /// <summary>Locks a fiscal year for good. After this nothing can be booked in it.</summary>
    public void LockFiscalYear(FiscalYear year)
    {
        Execute(_connection, "UPDATE fiscal_year SET is_locked = 1 WHERE id = $year", parameters: ("$year", _yearIds[Key(year)]));
        Ledger(year).Lock();
    }

    /// <summary>Adds an account. Its number cannot change later.</summary>
    public void AddAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (_chart.TryGet(account.Number, out _))
        {
            throw new ArgumentException($"Account {account.Number} already exists.", nameof(account));
        }

        using (var transaction = _connection.BeginTransaction())
        {
            InsertAccount(_connection, transaction, account);
            transaction.Commit();
        }

        Load();
    }

    /// <summary>Renames an account, or makes it inactive or active again.</summary>
    public void UpdateAccount(string number, string name, bool isActive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_chart.TryGet(number, out _))
        {
            throw new ArgumentException($"There is no account {number}.", nameof(number));
        }

        Execute(
            _connection,
            "UPDATE account SET name = $name, is_active = $active WHERE number = $number",
            parameters: [("$name", name.Trim()), ("$active", isActive ? 1 : 0), ("$number", number)]);
        Load();
    }

    /// <summary>Replaces the company settings.</summary>
    /// <exception cref="ArgumentException">The settings refer to accounts that do not exist.</exception>
    public void UpdateSettings(CompanySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = CompanySettingsValidator.Validate(settings, _chart);
        if (errors.Count > 0)
        {
            throw new ArgumentException($"The settings cannot be used: {errors[0].Kind}.", nameof(settings));
        }

        using (var transaction = _connection.BeginTransaction())
        {
            Execute(_connection, "DELETE FROM payment_method; DELETE FROM company;", transaction);
            WriteSettings(_connection, transaction, settings);
            transaction.Commit();
        }

        Load();
    }

    /// <summary>
    /// Stores a document in the inbox. Exactly the same document is stored only once; then the
    /// existing one is returned, with the voucher it belongs to if any.
    /// </summary>
    public AddAttachmentResult AddAttachment(string fileName, string contentType, ReadOnlySpan<byte> data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        if (data.IsEmpty)
        {
            throw new ArgumentException("A document cannot be empty.", nameof(data));
        }

        var sha256 = Convert.ToHexStringLower(SHA256.HashData(data));
        var existing = QueryAttachments("WHERE a.sha256 = $sha", ("$sha", sha256)).FirstOrDefault();
        if (existing is not null)
        {
            return new AddAttachmentResult(existing, AlreadyExisted: true);
        }

        var id = Scalar<long>(
            _connection,
            """
            INSERT INTO attachment (file_name, content_type, sha256, data, added_at)
            VALUES ($name, $type, $sha, $data, $now)
            RETURNING id
            """,
            ("$name", System.IO.Path.GetFileName(fileName)),
            ("$type", contentType),
            ("$sha", sha256),
            ("$data", data.ToArray()),
            ("$now", Timestamp(_clock)));
        return new AddAttachmentResult(FindAttachment(id)!, AlreadyExisted: false);
    }

    /// <summary>Documents that do not belong to any voucher yet, oldest first.</summary>
    public IReadOnlyList<AttachmentInfo> Inbox() => QueryAttachments("WHERE va.attachment_id IS NULL ORDER BY a.id");

    /// <summary>The documents of a booked voucher.</summary>
    public IReadOnlyList<AttachmentInfo> AttachmentsOf(FiscalYear year, int voucherNumber) =>
        QueryAttachments(
            "WHERE va.fiscal_year_id = $year AND va.voucher_number = $number ORDER BY a.id",
            ("$year", _yearIds[Key(year)]),
            ("$number", voucherNumber));

    public AttachmentInfo? FindAttachment(long id) => QueryAttachments("WHERE a.id = $id", ("$id", id)).FirstOrDefault();

    /// <summary>The content of a stored document.</summary>
    public byte[] ReadAttachment(long id) =>
        Scalar<byte[]>(_connection, "SELECT data FROM attachment WHERE id = $id", ("$id", id))
        ?? throw new ArgumentException($"There is no document {id}.", nameof(id));

    /// <summary>Removes a document from the inbox. A document that belongs to a voucher cannot be removed.</summary>
    public void RemoveFromInbox(long id)
    {
        var attachment = FindAttachment(id) ?? throw new ArgumentException($"There is no document {id}.", nameof(id));
        if (attachment.Voucher is not null)
        {
            throw new InvalidOperationException($"Document {id} belongs to a voucher and cannot be removed.");
        }

        Execute(_connection, "DELETE FROM attachment WHERE id = $id", parameters: ("$id", id));
    }

    /// <summary>
    /// Writes a complete copy of the file to another path, without closing it. The copy is itself a
    /// bookkeeping file that can be opened.
    /// </summary>
    public void BackupTo(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        using (var destination = new SqliteConnection(ConnectionString(destinationPath, create: true)))
        {
            destination.Open();
            _connection.BackupDatabase(destination);
        }

        SqliteConnection.ClearAllPools();
    }

    public void Dispose()
    {
        _connection.Dispose();
        SqliteConnection.ClearAllPools();
    }

    private static DateOnly Key(FiscalYear year)
    {
        ArgumentNullException.ThrowIfNull(year);
        return year.Start;
    }

    private void Load()
    {
        var accounts = new List<Account>();
        using (var command = Command(_connection, "SELECT number, name, type, is_active FROM account ORDER BY number"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                accounts.Add(new Account(reader.GetString(0), reader.GetString(1), ParseEnum<AccountType>(reader.GetString(2)), reader.GetInt64(3) == 1));
            }
        }

        _chart = new ChartOfAccounts(accounts);
        _settings = ReadSettings();

        _yearIds.Clear();
        _ledgers.Clear();
        var years = new List<(long Id, FiscalYear Year)>();
        using (var command = Command(_connection, "SELECT id, start_date, end_date, is_locked FROM fiscal_year ORDER BY start_date"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                years.Add((reader.GetInt64(0), new FiscalYear(ParseDate(reader.GetString(1)), ParseDate(reader.GetString(2)), reader.GetInt64(3) == 1)));
            }
        }

        foreach (var (id, year) in years)
        {
            try
            {
                _ledgers[year.Start] = new Ledger(year, _chart, ReadVouchers(id), ReadOpeningBalances(id));
                _yearIds[year.Start] = id;
            }
            catch (InvalidOperationException e)
            {
                throw new BookkeepingFileException(
                    BookkeepingFileErrorKind.InvalidBooks,
                    $"The books for the fiscal year starting {ToText(year.Start)} break a bookkeeping rule.",
                    e);
            }
        }
    }

    private CompanySettings ReadSettings()
    {
        string name, inputVat, outputVat;
        string? businessId;
        using (var command = Command(_connection, "SELECT name, business_id, input_vat_account, output_vat_account FROM company WHERE id = 1"))
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
            {
                throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no company settings.");
            }

            name = reader.GetString(0);
            businessId = reader.IsDBNull(1) ? null : reader.GetString(1);
            inputVat = reader.GetString(2);
            outputVat = reader.GetString(3);
        }

        var methods = new List<PaymentMethod>();
        using (var command = Command(_connection, "SELECT name, account_number FROM payment_method ORDER BY position"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                methods.Add(new PaymentMethod(reader.GetString(0), reader.GetString(1)));
            }
        }

        return new CompanySettings(name, businessId, new VatAccounts(inputVat, outputVat), methods);
    }

    private List<Voucher> ReadVouchers(long yearId)
    {
        var lines = new Dictionary<int, List<VoucherLine>>();
        using (var command = Command(
            _connection,
            """
            SELECT voucher_number, account_number, amount_cents, vat_code, vat_percent, vat_role
            FROM voucher_line WHERE fiscal_year_id = $year ORDER BY voucher_number, line_number
            """,
            ("$year", yearId)))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var vat = reader.IsDBNull(3)
                    ? null
                    : new VatTag(
                        ParseEnum<VatCode>(reader.GetString(3)),
                        decimal.Parse(reader.GetString(4), NumberStyles.Number, CultureInfo.InvariantCulture),
                        ParseEnum<VatLineRole>(reader.GetString(5)));
                var number = reader.GetInt32(0);
                if (!lines.TryGetValue(number, out var list))
                {
                    lines[number] = list = [];
                }

                list.Add(new VoucherLine(reader.GetString(1), new Money(reader.GetInt64(2)), vat));
            }
        }

        var vouchers = new List<Voucher>();
        using (var command = Command(
            _connection,
            "SELECT number, date, description, corrects_number, line_count FROM voucher WHERE fiscal_year_id = $year ORDER BY number",
            ("$year", yearId)))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var number = reader.GetInt32(0);
                var voucherLines = lines.GetValueOrDefault(number) ?? [];
                if (voucherLines.Count != reader.GetInt32(4))
                {
                    throw new InvalidOperationException($"Voucher {number} is missing lines.");
                }

                vouchers.Add(Voucher.Restore(
                    number,
                    ParseDate(reader.GetString(1)),
                    reader.GetString(2),
                    voucherLines,
                    reader.IsDBNull(3) ? null : reader.GetInt32(3)));
            }
        }

        return vouchers;
    }

    private Dictionary<string, Money> ReadOpeningBalances(long yearId)
    {
        var balances = new Dictionary<string, Money>();
        using var command = Command(_connection, "SELECT account_number, amount_cents FROM opening_balance WHERE fiscal_year_id = $year", ("$year", yearId));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            balances[reader.GetString(0)] = new Money(reader.GetInt64(1));
        }

        return balances;
    }

    private void Persist(FiscalYear year, Voucher voucher, IReadOnlyCollection<long> attachmentIds)
    {
        try
        {
            using var transaction = _connection.BeginTransaction();
            var yearId = _yearIds[Key(year)];
            Execute(
                _connection,
                """
                INSERT INTO voucher (fiscal_year_id, number, date, description, corrects_number, line_count, booked_at)
                VALUES ($year, $number, $date, $description, $corrects, $lines, $now)
                """,
                transaction,
                ("$year", yearId),
                ("$number", voucher.Number),
                ("$date", ToText(voucher.Date)),
                ("$description", voucher.Description),
                ("$corrects", voucher.CorrectsNumber),
                ("$lines", voucher.Lines.Count),
                ("$now", Timestamp(_clock)));

            for (var i = 0; i < voucher.Lines.Count; i++)
            {
                var line = voucher.Lines[i];
                Execute(
                    _connection,
                    """
                    INSERT INTO voucher_line (fiscal_year_id, voucher_number, line_number, account_number, amount_cents, vat_code, vat_percent, vat_role)
                    VALUES ($year, $number, $line, $account, $amount, $code, $percent, $role)
                    """,
                    transaction,
                    ("$year", yearId),
                    ("$number", voucher.Number),
                    ("$line", i + 1),
                    ("$account", line.AccountNumber),
                    ("$amount", line.Amount.Cents),
                    ("$code", line.Vat?.Code.ToString()),
                    ("$percent", line.Vat?.Percent.ToString(CultureInfo.InvariantCulture)),
                    ("$role", line.Vat?.Role.ToString()));
            }

            foreach (var id in attachmentIds)
            {
                Execute(
                    _connection,
                    "INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES ($year, $number, $id)",
                    transaction,
                    ("$year", yearId),
                    ("$number", voucher.Number),
                    ("$id", id));
            }

            transaction.Commit();
        }
        catch
        {
            // The voucher is in the ledger in memory but not in the file: read the books again so
            // that memory matches the file.
            Load();
            throw;
        }
    }

    private List<AttachmentInfo> QueryAttachments(string where, params (string Name, object? Value)[] parameters)
    {
        var result = new List<AttachmentInfo>();
        using var command = Command(
            _connection,
            $"""
            SELECT a.id, a.file_name, a.content_type, a.sha256, length(a.data), a.added_at, fy.start_date, va.voucher_number
            FROM attachment a
            LEFT JOIN voucher_attachment va ON va.attachment_id = a.id
            LEFT JOIN fiscal_year fy ON fy.id = va.fiscal_year_id
            {where}
            """,
            parameters);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var voucher = reader.IsDBNull(6) ? null : new VoucherReference(ParseDate(reader.GetString(6)), reader.GetInt32(7));
            result.Add(new AttachmentInfo(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt64(4),
                DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                voucher));
        }

        return result;
    }

    private static void InsertAccount(SqliteConnection connection, SqliteTransaction transaction, Account account) =>
        Execute(
            connection,
            "INSERT INTO account (number, name, type, is_active) VALUES ($number, $name, $type, $active)",
            transaction,
            ("$number", account.Number),
            ("$name", account.Name),
            ("$type", account.Type.ToString()),
            ("$active", account.IsActive ? 1 : 0));

    private static void WriteSettings(SqliteConnection connection, SqliteTransaction transaction, CompanySettings settings)
    {
        Execute(
            connection,
            "INSERT INTO company (id, name, business_id, input_vat_account, output_vat_account) VALUES (1, $name, $business, $input, $output)",
            transaction,
            ("$name", settings.CompanyName.Trim()),
            ("$business", string.IsNullOrWhiteSpace(settings.BusinessId) ? null : settings.BusinessId.Trim()),
            ("$input", settings.Vat.InputVatAccount),
            ("$output", settings.Vat.OutputVatAccount));
        for (var i = 0; i < settings.PaymentMethods.Count; i++)
        {
            Execute(
                connection,
                "INSERT INTO payment_method (position, name, account_number) VALUES ($position, $name, $account)",
                transaction,
                ("$position", i),
                ("$name", settings.PaymentMethods[i].Name.Trim()),
                ("$account", settings.PaymentMethods[i].AccountNumber));
        }
    }

    private static string ConnectionString(string path, bool create) => new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = create ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite,
        Pooling = false,
        ForeignKeys = true,
        DefaultTimeout = 2,
    }.ToString();

    private static SqliteConnection Connect(string path, bool create)
    {
        var connection = new SqliteConnection(ConnectionString(path, create));
        try
        {
            connection.Open();

            // Hold the file's lock for as long as it is open, so that no other program can change it.
            Execute(connection, "PRAGMA locking_mode = EXCLUSIVE;");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters) =>
        Command(connection, sql, null, parameters);

    private static SqliteCommand Command(SqliteConnection connection, string sql, SqliteTransaction? transaction, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, sql, transaction, parameters);
        command.ExecuteNonQuery();
    }

    private static void Execute(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters) =>
        Execute(connection, sql, null, parameters);

    private static T Scalar<T>(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, sql, parameters);
        var value = command.ExecuteScalar();
        return value is null or DBNull ? default! : (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
    }

    private static string ToText(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static DateOnly ParseDate(string text) => DateOnly.ParseExact(text, DateFormat, CultureInfo.InvariantCulture);

    private static string Timestamp(TimeProvider clock) => clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);

    private static TEnum ParseEnum<TEnum>(string text)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(text, ignoreCase: false, out var value) && Enum.IsDefined(value)
            ? value
            : throw new InvalidOperationException($"Unknown value '{text}' for {typeof(TEnum).Name}.");
}
