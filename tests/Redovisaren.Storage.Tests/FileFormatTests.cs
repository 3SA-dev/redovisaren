using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class FileFormatTests : IDisposable
{
    private const int VersionBeforeTemplates = Schema.FirstVersionWithTemplates - 1;
    private const int VersionBeforeStatementLines = Schema.FirstVersionWithStatementLines - 1;

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AFileFromBeforeTemplatesIsUpgradedWhenItIsOpened()
    {
        var path = CreateAndClose(_folder, _ => { });
        MakeFileOfVersion(path, VersionBeforeTemplates);

        using (var file = BookkeepingFile.Open(path))
        {
            Assert.Empty(file.Settings().Templates);
            Assert.Empty(file.UpdateSettings(file.Settings().WithTemplate(ServiceTemplate("Molntjänst"))));
        }

        Assert.Equal(Schema.Version, VersionOf(path));
        using var reopened = BookkeepingFile.Open(path);
        Assert.Equal(ServiceTemplate("Molntjänst"), Assert.Single(reopened.Settings().Templates));
    }

    [Fact]
    public void ACopyFromBeforeTemplatesIsReadWithoutChangingItAndRestoredAsAFileOfThisVersion()
    {
        var copy = _folder.File("kopia" + BackupFolder.Extension);
        File.Copy(CreateAndClose(_folder, _ => { }), copy);
        MakeFileOfVersion(copy, VersionBeforeTemplates);

        Assert.Equal(Settings().CompanyName, BookkeepingFile.ReadCopy(copy).CompanyName);
        using (var restored = BookkeepingFile.Restore(copy, _folder.File("återställd" + BookkeepingFile.Extension)))
        {
            Assert.Empty(restored.UpdateSettings(restored.Settings().WithTemplate(ServiceTemplate("Molntjänst"))));
        }

        Assert.Equal(VersionBeforeTemplates, VersionOf(copy));
    }

    [Fact]
    public void AFileFromBeforeTheLinesOfTheBokslutIsUpgradedWithoutLinesWhenItIsOpened()
    {
        var path = CreateAndClose(_folder, _ => { });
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
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, "DELETE FROM file_info WHERE key = 'revision'");
        }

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
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, "DELETE FROM file_info WHERE key IN ('id', 'revision')");
        }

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

    /// <summary>Checks that the values of <typeparamref name="TEnum"/> have exactly these names, in any order.</summary>
    private static void AssertStoredNames<TEnum>(params string[] storedNames)
        where TEnum : struct, Enum =>
        Assert.Equal(storedNames.Order(StringComparer.Ordinal), Enum.GetNames<TEnum>().Order(StringComparer.Ordinal));
}
