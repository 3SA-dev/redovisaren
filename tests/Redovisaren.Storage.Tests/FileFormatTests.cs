using System.Security.Cryptography;
using System.Text;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class FileFormatTests : IDisposable
{
    private const int VersionBeforeTemplates = Schema.FirstVersionWithTemplates - 1;
    private const int VersionBeforeStatementLines = Schema.FirstVersionWithStatementLines - 1;
    private const int VersionBeforeInvoices = Schema.FirstVersionWithInvoices - 1;

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AFileFromBeforeTemplatesIsUpgradedWhenItIsOpened()
    {
        var path = CreateAndClose(_folder);
        MakeFileOfVersion(path, VersionBeforeTemplates);

        using (var file = BookkeepingFile.Open(path))
        {
            Assert.Empty(file.Settings().Templates);
            Assert.Empty(file.SaveTemplate(ServiceTemplate("Molntjänst")));
        }

        Assert.Equal(Schema.Version, VersionOf(path));
        using var reopened = BookkeepingFile.Open(path);
        Assert.Equal(ServiceTemplate("Molntjänst"), Assert.Single(reopened.Settings().Templates));
    }

    [Fact]
    public void ACopyFromBeforeTemplatesIsReadWithoutChangingItAndRestoredAsAFileOfThisVersion()
    {
        var copy = _folder.File("kopia" + BackupFolder.Extension);
        File.Copy(CreateAndClose(_folder), copy);
        MakeFileOfVersion(copy, VersionBeforeTemplates);

        Assert.Equal(Settings().CompanyName, BookkeepingFile.ReadCopy(copy).CompanyName);
        using (var restored = BookkeepingFile.Restore(copy, _folder.File("återställd" + BookkeepingFile.Extension)))
        {
            Assert.Empty(restored.SaveTemplate(ServiceTemplate("Molntjänst")));
        }

        Assert.Equal(VersionBeforeTemplates, VersionOf(copy));
    }

    [Fact]
    public void AFileFromBeforeTheLinesOfTheBokslutIsUpgradedWithoutLinesWhenItIsOpened()
    {
        var path = CreateAndClose(_folder);
        MakeFileOfVersion(path, VersionBeforeStatementLines);

        using (var file = BookkeepingFile.Open(path))
        {
            Assert.All(file.Chart().Accounts, account => Assert.Null(account.Line));
            Assert.Empty(file.UpdateAccount(Bank, new Account(Bank, "Bankkonto", AccountType.Asset, line: StatementLine.CashAndBank)));
        }

        Assert.Equal(Schema.Version, VersionOf(path));
        using var reopened = BookkeepingFile.Open(path);
        Assert.True(reopened.Chart().TryGet(Bank, out var bank));
        Assert.Equal(StatementLine.CashAndBank, bank.Line);
    }

    [Fact]
    public void AFileFromBeforeInvoicesIsUpgradedWithoutThemWhenItIsOpened()
    {
        var path = CreateAndClose(_folder);
        MakeFileOfVersion(path, VersionBeforeInvoices);

        using (var file = BookkeepingFile.Open(path))
        {
            Assert.Null(file.Settings().Invoicing);
            Assert.Empty(file.Invoices());
            file.AddAccount(ReceivablesAccount());
            Assert.Empty(file.UpdateSettings(InvoicingSettings()));
        }

        Assert.Equal(Schema.Version, VersionOf(path));
        using var reopened = BookkeepingFile.Open(path);
        Assert.Equal(InvoiceTerms(), reopened.Settings().Invoicing);
    }

    [Fact]
    public void TheTablesOfEachVersionStayAsTheyWereReleased()
    {
        // Files made with each version exist, and their upgrade starts from the tables they have. Changing
        // CreateTables or an earlier step would give new files other tables than upgraded files, so a change of
        // the tables is always a new step last, whose fingerprint is added here.
        string[] released =
        [
            "BD5A7DBF0E4F5C629BEF744D96DF261DFD4A1151AAB99537DD811AC4AE52587C", // 1: CreateTables
            "3C9E4878828916EB6F814AA25B258022EA8513D28B36E7BAEDE84935FECECCCE", // 2: AddTemplates
            "EB58BD8FAAD04CFCCDD940FEC1707B85841BB48A934992FCE35DCFA1B052C6E6", // 3: AddStatementLines
            "F3D57BA2921FC14A26D0DB5BA70AB9B9EB0648A80B8D0A12F52C05BF1A47E4A6", // 4: AddInvoices
        ];

        string[] now = [Fingerprint(Schema.CreateTables), .. Schema.Upgrades.Select(Fingerprint)];

        Assert.Equal(released, now);
    }

    [Fact]
    public void TheNamesStoredInTheFileStayTheSame()
    {
        // The file stores these values by name, and it must stay readable for many years. Renaming or
        // removing one in the code would make every existing file that has it unreadable. A new value is
        // fine, and is added here too, so that its name is kept from then on. The order does not matter.
        AssertStoredNames<AccountType>("Asset", "Liability", "Equity", "Revenue", "Expense");
        AssertStoredNames<VatCode>("None", "DomesticPurchase", "DomesticSale", "ForeignServicePurchase");
        AssertStoredNames<VatLineRole>("Base", "InputVat", "OutputVat");
        AssertStoredNames<VatRateKind>("General", "Reduced", "Lowest");
        AssertStoredNames<StatementLine>(
            "NetTurnover", "ChangeInInventories", "WorkForOwnUse", "OtherOperatingIncome", "MaterialsAndServices", "PersonnelExpenses",
            "DepreciationAndImpairment", "OtherOperatingExpenses", "FinancialIncomeAndExpenses", "Appropriations", "IncomeTax",
            "OtherDirectTaxes", "IntangibleAssets", "TangibleAssets", "Investments", "Inventories", "Receivables", "Securities",
            "CashAndBank", "ShareCapital", "SharePremiumFund", "RevaluationFund", "OtherFunds", "RetainedEarnings",
            "AccumulatedAppropriations", "Provisions", "LongTermLiabilities", "ShortTermLiabilities");
    }

    [Fact]
    public void AFileFromBeforeRevisionsGetsOneWhenItIsOpened()
    {
        var path = CreateAndClose(_folder);
        RawExecute(path, "DELETE FROM file_info WHERE key = 'revision'");

        string first;
        using (var opened = BookkeepingFile.Open(path))
        {
            first = opened.Revision();
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(first, reopened.Revision());
    }

    [Fact]
    public void AFileFromBeforeIdsAndRevisionsGetsThemWhenItIsOpened()
    {
        var path = CreateAndClose(_folder);
        RawExecute(path, "DELETE FROM file_info WHERE key IN ('id', 'revision')");

        string id;
        string revision;
        using (var opened = BookkeepingFile.Open(path))
        {
            id = opened.Id();
            revision = opened.Revision();
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(id, reopened.Id());
        Assert.Equal(revision, reopened.Revision());
    }

    /// <summary>
    /// Makes a closed file into one as an older version of the program wrote it, by undoing the upgrades after that
    /// version, the last one first.
    /// </summary>
    private static void MakeFileOfVersion(string path, int version)
    {
        using var raw = RawConnection(path);
        if (version < Schema.FirstVersionWithInvoices)
        {
            RawExecute(raw, "DROP TABLE invoice; DROP TABLE invoicing;");
        }

        if (version < Schema.FirstVersionWithStatementLines)
        {
            RawExecute(raw, "ALTER TABLE account DROP COLUMN statement_line;");
        }

        if (version < Schema.FirstVersionWithTemplates)
        {
            RawExecute(raw, "DROP TABLE entry_template;");
        }

        RawExecute(raw, $"PRAGMA user_version = {version};");
    }

    /// <summary>The SHA-256 of a version's SQL, the same whichever line endings the source was checked out with.</summary>
    private static string Fingerprint(string sql) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql.ReplaceLineEndings("\n"))));

    /// <summary>Checks that the values of <typeparamref name="TEnum"/> have exactly these names, in any order.</summary>
    private static void AssertStoredNames<TEnum>(params string[] storedNames)
        where TEnum : struct, Enum =>
        Assert.Equal(storedNames.Order(StringComparer.Ordinal), Enum.GetNames<TEnum>().Order(StringComparer.Ordinal));
}
