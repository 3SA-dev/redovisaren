using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;

namespace Redovisaren.Storage;

// The file format: checking and upgrading a file, writing the books of a new file, and the values about the file itself.
public sealed partial class BookkeepingFile
{
    // The keys of the values about the file itself, in the table file_info.
    private const string RevisionKey = "revision";
    private const string IdKey = "id";
    private const string CreatedAtKey = "created_at";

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
    /// Whether the file's tables have what a version brought, such as templates. Only a copy that is read without being
    /// upgraded can lack it.
    /// </summary>
    /// <param name="firstVersion">The first version with it, such as <see cref="Schema.FirstVersionWithTemplates"/>.</param>
    private bool FileHas(int firstVersion) => FileVersion() >= firstVersion;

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
    /// Reads the settings, the invoices and the books, which checks that they can be read, and checks the books of each
    /// fiscal year against every bookkeeping rule. Only reads.
    /// </summary>
    private void CheckBooks()
    {
        _ = Settings();
        _ = Invoices();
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

    private void WriteNewBooks(CompanySettings settings, ChartOfAccounts chart, FiscalYear firstYear) => Write(transaction =>
    {
        Execute(transaction, Schema.CreateTables);
        UpgradeTables(transaction, Schema.OldestVersion);
        Execute(transaction, $"PRAGMA application_id = {Schema.ApplicationId}");
        WriteInfo(transaction, CreatedAtKey, DateTimeOffset.UtcNow);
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

    /// <summary>The file's revision, or null in a file made before files had revisions.</summary>
    private string? ReadRevision() => ReadInfo(RevisionKey);

    /// <summary>The file's id, or null in a file made before files had ids.</summary>
    private string? ReadId() => ReadInfo(IdKey);

    private void SetId(SqliteTransaction transaction, string id) => WriteInfo(transaction, IdKey, id);

    /// <summary>
    /// A new id for a file: eight random hexadecimal digits. The id is part of the name of every copy of the file, so it
    /// is short, but still long enough that two of the owner's files never get the same one.
    /// </summary>
    private static string NewId() => RandomNumberGenerator.GetHexString(8, lowercase: true);

    /// <summary>A value about the file itself, or null when the file has none.</summary>
    private string? ReadInfo(string key) =>
        Query("SELECT value FROM file_info WHERE key = $key", row => row.GetString(0), ("$key", key)).SingleOrDefault();

    /// <summary>A value about the file itself, which every file of this version has.</summary>
    /// <exception cref="BookkeepingFileException">The file has no such value, so it was changed by another program.</exception>
    private string RequireInfo(string key) =>
        ReadInfo(key) ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"The file has no {key}.");

    /// <summary>Sets a value about the file itself.</summary>
    private void WriteInfo(SqliteTransaction transaction, string key, object value) => Execute(
        transaction,
        "INSERT INTO file_info (key, value) VALUES ($key, $value) ON CONFLICT (key) DO UPDATE SET value = excluded.value",
        ("$key", key),
        ("$value", value));
}
