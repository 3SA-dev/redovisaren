using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Vat;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class AccountsAndSettingsTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AnInactiveAccountKeepsItsOldVouchersButTakesNoNewOnes()
    {
        var draft = new VoucherDraft(new(2026, 2, 1), "Program", [Line("7700", 5.00m), Line(OwnerLoan, -5.00m)]);
        var path = CreateAndClose(_folder, file =>
        {
            file.AddAccount(new Account("7700", "Programvara", AccountType.Expense));
            file.BookWithReceipt(draft);

            Assert.Empty(file.UpdateAccount("7700", new Account("7700", "Programvara (gammalt)", AccountType.Expense, isActive: false)));

            Assert.Contains(file.TryBookWithReceipt(draft).Errors, e => e.Kind == VoucherErrorKind.InactiveAccount);
        });

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(Euros(5.00m), reopened.Ledger(Year2026()).Balance("7700"));
    }

    [Fact]
    public void TheAccountsTheSettingsUseStayActive()
    {
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Contains(
                file.UpdateAccount(InputVat, new Account(InputVat, "Ingående moms", AccountType.Asset, isActive: false)),
                e => e is { Kind: SettingsErrorKind.InactiveAccount, Part: SettingsPart.VatAccounts, AccountNumber: InputVat });
            Assert.Contains(
                file.UpdateSettings(Settings() with { PaymentMethods = [new PaymentMethod("Gammal kassa", RetiredAccount)] }),
                e => e is { Kind: SettingsErrorKind.InactiveAccount, Part: SettingsPart.PaymentMethods, Index: 0 });
        });

        using var reopened = BookkeepingFile.Open(path);

        Assert.True(reopened.Chart().TryGet(InputVat, out var inputVat) && inputVat.IsActive);
        Assert.Equivalent(Settings(), reopened.Settings(), strict: true);
    }

    [Fact]
    public void AnUnusedAccountCanBeChangedCompletelyOrRemoved()
    {
        var path = CreateAndClose(_folder, file =>
        {
            file.AddAccount(new Account("7700", "Programvara", AccountType.Expense));
            file.AddAccount(new Account("7710", "Felskrivet konto", AccountType.Expense));

            Assert.Empty(file.UpdateAccount("7700", new Account("3100", "Provisioner", AccountType.Revenue)));
            Assert.Empty(file.RemoveAccount("7710"));
        });

        using var reopened = BookkeepingFile.Open(path);
        var chart = reopened.Chart();

        Assert.True(chart.TryGet("3100", out var changed));
        Assert.Equal(new Account("3100", "Provisioner", AccountType.Revenue), changed);
        Assert.False(chart.TryGet("7700", out _));
        Assert.False(chart.TryGet("7710", out _));
    }

    [Fact]
    public void RefusesAnAccountWithTheNumberOfAnother()
    {
        using var file = CreateFile(_folder);

        Assert.Throws<ArgumentException>(() => file.AddAccount(new Account(Bank, "Ett annat bankkonto", AccountType.Asset)));
        Assert.Throws<ArgumentException>(() => file.UpdateAccount(ItServices, new Account(Sales, "IT-tjänster", AccountType.Expense)));
    }

    [Fact]
    public void AUsedAccountKeepsItsNumberAndTypeAndStaysInTheChart()
    {
        var path = CreateAndClose(_folder, file =>
        {
            file.BookWithReceipt(Purchase(5.00m));
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 100m), (OwnerLoan, -100m))));

            Assert.True(file.IsAccountUsed(OfficeSupplies));
            Assert.True(file.IsAccountUsed(Bank));
            Assert.False(file.IsAccountUsed(ItServices));

            Assert.Throws<InvalidOperationException>(() => file.UpdateAccount(OfficeSupplies, new Account("7601", "Kontorsmaterial", AccountType.Expense)));
            Assert.Throws<InvalidOperationException>(() => file.UpdateAccount(Bank, new Account(Bank, "Bankkonto", AccountType.Expense)));
            Assert.Throws<InvalidOperationException>(() => file.RemoveAccount(OfficeSupplies));
            Assert.Throws<InvalidOperationException>(() => file.RemoveAccount(Bank));

            Assert.Empty(file.UpdateAccount(
                OfficeSupplies, new Account(OfficeSupplies, "Kontorsvaror", AccountType.Expense, line: StatementLine.MaterialsAndServices)));
        });

        using var reopened = BookkeepingFile.Open(path);

        Assert.True(reopened.Chart().TryGet(OfficeSupplies, out var renamed));
        Assert.Equal("Kontorsvaror", renamed.Name);
        Assert.Equal(StatementLine.MaterialsAndServices, renamed.Line);
        Assert.Equal(Euros(5.00m), reopened.Ledger(Year2026()).Balance(OfficeSupplies));
        Assert.Equal(Euros(100m), reopened.Ledger(Year2026()).Balance(Bank));
    }

    [Fact]
    public void TheSettingsFollowAnAccountToANewNumberAndKeepItFromBeingRemoved()
    {
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.UpdateAccount(Bank, new Account("1911", "Bankkonto", AccountType.Asset)));
            Assert.Empty(file.UpdateAccount(InputVat, new Account("1764", "Ingående moms", AccountType.Asset)));
            Assert.Empty(file.UpdateAccount(OutputVat, new Account("2940", "Utgående moms", AccountType.Liability)));

            Assert.Contains(
                file.RemoveAccount(OwnerLoan),
                e => e is { Kind: SettingsErrorKind.UnknownAccount, Part: SettingsPart.PaymentMethods, Index: 1, AccountNumber: OwnerLoan });
        });

        using var reopened = BookkeepingFile.Open(path);
        var settings = reopened.Settings();

        Assert.Equal(["1911", OwnerLoan], settings.PaymentMethods.Select(m => m.AccountNumber));
        Assert.Equal(new VatAccounts("1764", "2940"), settings.Vat);
        Assert.True(reopened.Chart().TryGet(OwnerLoan, out _));
    }

    [Fact]
    public void TheTemplatesFollowAnAccountToANewNumberAndKeepItActive()
    {
        var path = CreateAndClose(_folder, file =>
        {
            file.AddAccount(new Account("6810", "Molntjänster", AccountType.Expense));
            file.AddAccount(new Account("2340", "Kreditkort", AccountType.Liability));
            var template = ServiceTemplate("Molntjänst") with { AccountNumber = "6810", CounterAccountNumber = "2340" };
            Assert.Empty(file.UpdateSettings(file.Settings().WithTemplate(template)));

            Assert.Empty(file.UpdateAccount("6810", new Account("6820", "Molntjänster", AccountType.Expense)));
            Assert.Empty(file.UpdateAccount("2340", new Account("2350", "Kreditkort", AccountType.Liability)));
            Assert.Contains(
                file.UpdateAccount("6820", new Account("6820", "Molntjänster", AccountType.Expense, isActive: false)),
                e => e is { Kind: SettingsErrorKind.InactiveAccount, Part: SettingsPart.Templates, Index: 0, AccountNumber: "6820" });
            Assert.Contains(
                file.RemoveAccount("6820"),
                e => e is { Kind: SettingsErrorKind.UnknownAccount, Part: SettingsPart.Templates, Index: 0, AccountNumber: "6820" });
        });

        using var reopened = BookkeepingFile.Open(path);
        var template = Assert.Single(reopened.Settings().Templates);

        Assert.Equal(("6820", "2350"), (template.AccountNumber, template.CounterAccountNumber));
        Assert.True(reopened.Chart().TryGet("6820", out var account) && account.IsActive);
    }

    [Fact]
    public void AnAccountKeepsATypeThatTheVatCodesOfItsTemplatesFit()
    {
        var path = CreateAndClose(_folder, file =>
        {
            file.AddAccount(new Account("6810", "Molntjänster", AccountType.Expense));
            Assert.Empty(file.UpdateSettings(file.Settings().WithTemplate(ServiceTemplate("Molntjänst") with { AccountNumber = "6810" })));

            Assert.Contains(
                file.UpdateAccount("6810", new Account("6810", "Molntjänster", AccountType.Revenue)),
                e => e is { Kind: SettingsErrorKind.VatCodeDoesNotFitAccount, Part: SettingsPart.Templates, Index: 0, AccountNumber: "6810" });
            Assert.Empty(file.UpdateAccount("6810", new Account("6810", "Molntjänster", AccountType.Asset)));
        });

        using var reopened = BookkeepingFile.Open(path);

        Assert.True(reopened.Chart().TryGet("6810", out var account));
        Assert.Equal(AccountType.Asset, account.Type);
    }

    [Fact]
    public void AnOldWrongTemplateStopsOnlyTheSettingsUntilItIsPutRight()
    {
        // A template saved before its VAT code had to fit its account: VAT on sales on a cost account.
        var path = CreateAndClose(_folder, file =>
        {
            file.AddAccount(new Account("6810", "Molntjänster", AccountType.Expense));
            Assert.Empty(file.UpdateSettings(Settings() with { Templates = [ServiceTemplate("Första mall"), ServiceTemplate("Gammal mall")] }));
        });
        RawExecute(path, "UPDATE entry_template SET vat_code = 'DomesticSale' WHERE name = 'Gammal mall'");
        var oldError = new SettingsError(SettingsErrorKind.VatCodeDoesNotFitAccount, SettingsPart.Templates, 1, ItServices);

        using var file = BookkeepingFile.Open(path);

        // The chart and the templates saved from receipts are refused only for what they break themselves.
        Assert.Empty(file.UpdateAccount("6810", new Account("6810", "Molntjänster och webbhotell", AccountType.Expense)));
        Assert.Empty(file.RemoveAccount("6810"));
        Assert.Empty(file.SaveTemplate(ServiceTemplate("Ny mall")));
        Assert.Equal(
            oldError with { Index = 3 },
            Assert.Single(file.SaveTemplate(ServiceTemplate("Fel mall") with { VatCode = VatCode.DomesticSale })));

        // The settings are saved only once the old template is put right, and the error is about its row.
        Assert.Equal(oldError, Assert.Single(file.UpdateSettings(file.Settings() with { CompanyName = "Nytt namn Ab" })));
        Assert.Equal(
            oldError with { Index = 0 },
            Assert.Single(file.UpdateSettings(file.Settings() with { Templates = [.. file.Settings().Templates.Skip(1)] })));
        Assert.Empty(file.SaveTemplate(ServiceTemplate("Gammal mall")));
        Assert.Empty(file.UpdateSettings(file.Settings() with { CompanyName = "Nytt namn Ab" }));
        Assert.Equal(["Första mall", "Gammal mall", "Ny mall"], file.Settings().Templates.Select(t => t.Name));
    }

    [Fact]
    public void ChangedSettingsAreKeptAndWrongOnesRefused()
    {
        var changed = Settings() with
        {
            PaymentMethods = [new PaymentMethod("Betalt privat", OwnerLoan)],
            Templates = [ServiceTemplate("Molntjänst", euros: 20.00m), ServiceTemplate("Webbhotell")],
        };
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.UpdateSettings(Settings() with { Templates = [ServiceTemplate("Gammal mall")] }));
            Assert.Empty(file.UpdateSettings(changed));
            Assert.Contains(file.UpdateSettings(changed with { CompanyName = " " }), e => e is { Kind: SettingsErrorKind.MissingName, Part: SettingsPart.Company });
        });

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equivalent(changed, reopened.Settings(), strict: true);
    }
}
