using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;

namespace Redovisaren.Storage.Tests;

/// <summary>A folder for one test's files, removed afterwards. All data is made up (CLAUDE.md rule 28).</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "redovisaren-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(Path, recursive: true);
    }
}

internal static class TestFiles
{
    public const string Bank = "1910";
    public const string InputVat = "1763";
    public const string OwnerLoan = "2330";
    public const string OutputVat = "2939";
    public const string Sales = "3000";
    public const string OfficeSupplies = "7600";

    public static readonly FiscalYear Year2026 = new(new(2026, 1, 1), new(2026, 12, 31));

    public static IReadOnlyList<Account> Accounts() =>
    [
        new Account(Bank, "Bankkonto", AccountType.Asset),
        new Account(InputVat, "Ingående moms", AccountType.Asset),
        new Account(OwnerLoan, "Skuld till delägare", AccountType.Liability),
        new Account(OutputVat, "Utgående moms", AccountType.Liability),
        new Account(Sales, "Försäljning", AccountType.Revenue),
        new Account(OfficeSupplies, "Kontorsmaterial", AccountType.Expense),
    ];

    public static CompanySettings Settings() => new(
        "Exempelbolaget Ab",
        "1234567-8",
        new VatAccounts(InputVat, OutputVat),
        [new PaymentMethod("Bolagets bankkonto", Bank), new PaymentMethod("Betalt privat", OwnerLoan)]);

    public static BookkeepingFile CreateFile(TempFolder folder, string name = "bolaget.redovisaren") =>
        BookkeepingFile.Create(folder.File(name), Settings(), Accounts(), Year2026);

    /// <summary>12,55 € of office supplies with VAT, paid privately.</summary>
    public static VoucherDraft PurchaseWithVat(DateOnly? date = null)
    {
        var entry = new SimpleEntry(date ?? new DateOnly(2026, 3, 15), "Kontorsmaterial", EntryDirection.Expense,
            Money.FromEuros(12.55m), OfficeSupplies, OwnerLoan, VatCode.DomesticPurchase);
        return SimpleEntryBuilder.Build(entry, Settings().Vat, VatRateTable.Finland).Draft!;
    }

    /// <summary>Opens the file directly with SQLite, past all the program's checks.</summary>
    public static SqliteConnection RawConnection(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    public static void RawExecute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
