using Redovisaren.Core.Accounting;
using Redovisaren.Core.Invoicing;
using Redovisaren.Core.Vat;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class CompanySettingsTests
{
    [Fact]
    public void RefusesSettingsWithoutACompanyNameOrAnyPaymentMethod()
    {
        var settings = Settings() with { CompanyName = " ", PaymentMethods = [] };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.MissingName, SettingsPart.Company),
                new SettingsError(SettingsErrorKind.NoPaymentMethods, SettingsPart.PaymentMethods),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
    }

    [Fact]
    public void RefusesAPaymentMethodWithoutANameOrWithTheNameOfAnother()
    {
        var settings = Settings() with
        {
            PaymentMethods = [new PaymentMethod("Bank", Bank), new PaymentMethod(" ", OwnerLoan), new PaymentMethod(" BANK ", OwnerLoan)],
        };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.MissingName, SettingsPart.PaymentMethods, 1),
                new SettingsError(SettingsErrorKind.DuplicateName, SettingsPart.PaymentMethods, 2),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
    }

    [Fact]
    public void RefusesVatAccountsAndPaymentMethodsThatNewVouchersCannotUse()
    {
        var settings = Settings() with
        {
            Vat = new VatAccounts("1999", RetiredAccount),
            PaymentMethods = [new PaymentMethod("Bank", "1999"), new PaymentMethod("Privat", RetiredAccount)],
        };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.UnknownAccount, SettingsPart.VatAccounts, AccountNumber: "1999"),
                new SettingsError(SettingsErrorKind.InactiveAccount, SettingsPart.VatAccounts, AccountNumber: RetiredAccount),
                new SettingsError(SettingsErrorKind.UnknownAccount, SettingsPart.PaymentMethods, 0, "1999"),
                new SettingsError(SettingsErrorKind.InactiveAccount, SettingsPart.PaymentMethods, 1, RetiredAccount),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
    }

    [Fact]
    public void RefusesATemplateWithoutANameOrWithTheNameOfAnother()
    {
        var settings = Settings() with { Templates = [ServiceTemplate("Molntjänst"), ServiceTemplate(" "), ServiceTemplate(" MOLNTJÄNST ")] };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.MissingName, SettingsPart.Templates, 1),
                new SettingsError(SettingsErrorKind.DuplicateName, SettingsPart.Templates, 2),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
    }

    [Fact]
    public void RefusesATemplateWithAnAccountThatNewVouchersCannotUse()
    {
        var settings = Settings() with
        {
            Templates =
            [
                ServiceTemplate("Molntjänst") with { AccountNumber = "6999" },
                ServiceTemplate("Webbhotell") with { CounterAccountNumber = RetiredAccount },
            ],
        };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.UnknownAccount, SettingsPart.Templates, 0, "6999"),
                new SettingsError(SettingsErrorKind.InactiveAccount, SettingsPart.Templates, 1, RetiredAccount),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
    }

    [Fact]
    public void RefusesATemplateWhoseVatCodeDoesNotFitItsAccount()
    {
        var settings = Settings() with
        {
            Templates =
            [
                ServiceTemplate("Molntjänst"),
                ServiceTemplate("Provision") with { AccountNumber = Sales },
                ServiceTemplate("Konsultarvode") with { VatCode = VatCode.DomesticSale },
                ServiceTemplate("Bankavgift") with { AccountNumber = Sales, VatCode = VatCode.None },
            ],
        };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.VatCodeDoesNotFitAccount, SettingsPart.Templates, 1, Sales),
                new SettingsError(SettingsErrorKind.VatCodeDoesNotFitAccount, SettingsPart.Templates, 2, ItServices),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
    }

    [Fact]
    public void AChangeOfTheChartIsRefusedOnlyForWhatItBreaks()
    {
        // The second template has VAT on sales on a cost account, as a template saved before the rule could have.
        var settings = Settings() with
        {
            Templates = [ServiceTemplate("Molntjänst"), ServiceTemplate("Gammal mall") with { VatCode = VatCode.DomesticSale }],
        };

        Assert.Empty(ErrorsWith(new Account(ItServices, "IT-tjänster och webbhotell", AccountType.Expense)));
        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.InactiveAccount, SettingsPart.Templates, 0, ItServices),
                new SettingsError(SettingsErrorKind.InactiveAccount, SettingsPart.Templates, 1, ItServices),
            ],
            ErrorsWith(new Account(ItServices, "IT-tjänster", AccountType.Expense, isActive: false)));

        // As a revenue account it fits the old template, but no longer the first.
        Assert.Equal(
            [new SettingsError(SettingsErrorKind.VatCodeDoesNotFitAccount, SettingsPart.Templates, 0, ItServices)],
            ErrorsWith(new Account(ItServices, "IT-tjänster", AccountType.Revenue)));

        IReadOnlyList<SettingsError> ErrorsWith(Account changed) =>
            CompanySettingsValidator.ChartChangeErrors(settings, Chart(), ChartWith(changed));
    }

    [Fact]
    public void ATemplateIsRefusedOnlyForWhatIsWrongWithItself()
    {
        var oldWrong = ServiceTemplate("Gammal mall") with { VatCode = VatCode.DomesticSale };
        var settings = Settings() with { Templates = [oldWrong, ServiceTemplate("Ny mall")] };

        Assert.Empty(CompanySettingsValidator.TemplateErrors(settings, Chart(), "Ny mall"));
        Assert.Equal(
            [new SettingsError(SettingsErrorKind.VatCodeDoesNotFitAccount, SettingsPart.Templates, 1, ItServices)],
            CompanySettingsValidator.TemplateErrors(settings with { Templates = [oldWrong, oldWrong with { Name = "Ny mall" }] }, Chart(), "Ny mall"));
        Assert.Throws<ArgumentException>(() => CompanySettingsValidator.TemplateErrors(settings, Chart(), "Hyra"));
    }

    [Fact]
    public void ATemplatesPaymentMethodIsTheOneThatGoesThroughItsCounterAccount()
    {
        var settings = Settings();

        Assert.Equal(new PaymentMethod("Betalt privat", OwnerLoan), settings.PaymentMethodOf(ServiceTemplate("Molntjänst")));
        Assert.Null(settings.PaymentMethodOf(ServiceTemplate("Molntjänst") with { CounterAccountNumber = Sales }));
    }

    [Fact]
    public void ATemplateSavedWithTheNameOfAnotherTakesItsPlace()
    {
        var settings = Settings() with { Templates = [ServiceTemplate("Molntjänst"), ServiceTemplate("Webbhotell")] };
        var changed = ServiceTemplate(" molntjänst", euros: 20.00m);

        var saved = settings.WithTemplate(changed);

        Assert.Equal([changed, settings.Templates[1]], saved.Templates);
        Assert.Equal(ServiceTemplate("Molntjänst"), settings.Templates[0]);
    }

    [Fact]
    public void ATemplateWithANewNameIsSavedLast()
    {
        var settings = Settings() with { Templates = [ServiceTemplate("Molntjänst")] };

        var saved = settings.WithTemplate(ServiceTemplate("Webbhotell"));

        Assert.Equal(["Molntjänst", "Webbhotell"], saved.Templates.Select(template => template.Name));
        Assert.Single(settings.Templates);
    }

    [Fact]
    public void AcceptsInvoicingThatHasWhatTheInvoicesNeed()
    {
        Assert.Empty(CompanySettingsValidator.Validate(InvoicingSettings(), InvoicingChart()));
    }

    /// <summary>A file from before invoicing may have any text as its FO-nummer, and the settings must still be saved.</summary>
    [Fact]
    public void ChecksTheFoNummerOnlyOfACompanyThatInvoices()
    {
        Assert.Empty(CompanySettingsValidator.Validate(Settings() with { BusinessId = "FO 1234567" }, Chart()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12345678")]
    [InlineData("1234567-")]
    [InlineData("123456-78")]
    public void RefusesInvoicingWithoutAnFoNummerWrittenAsOne(string? businessId)
    {
        var settings = InvoicingSettings() with { BusinessId = businessId };

        Assert.Equal(
            [new SettingsError(SettingsErrorKind.InvalidBusinessId, SettingsPart.Company)],
            CompanySettingsValidator.Validate(settings, InvoicingChart()));
    }

    [Fact]
    public void RefusesInvoicingWithoutAnAddressOrBankDetailsThatACustomerCanPayTo()
    {
        var settings = InvoicingSettings() with
        {
            Invoicing = InvoiceTerms() with { Address = " ", Iban = "FI2112345600000786", Bic = "EXMP" },
        };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.MissingAddress, SettingsPart.Invoicing),
                new SettingsError(SettingsErrorKind.InvalidIban, SettingsPart.Invoicing),
                new SettingsError(SettingsErrorKind.InvalidBic, SettingsPart.Invoicing),
            ],
            CompanySettingsValidator.Validate(settings, InvoicingChart()));
    }

    [Theory]
    [InlineData(-1, 1, SettingsErrorKind.InvalidPaymentTerm)]
    [InlineData(366, 1, SettingsErrorKind.InvalidPaymentTerm)]
    [InlineData(14, 0, SettingsErrorKind.InvalidFirstNumber)]
    [InlineData(14, 1_000_000_000, SettingsErrorKind.InvalidFirstNumber)]
    public void RefusesAPaymentTermOrAFirstNumberOutOfRange(int days, int firstNumber, SettingsErrorKind error)
    {
        var settings = InvoicingSettings() with { Invoicing = InvoiceTerms() with { PaymentTermDays = days, FirstNumber = firstNumber } };

        Assert.Equal([new SettingsError(error, SettingsPart.Invoicing)], CompanySettingsValidator.Validate(settings, InvoicingChart()));
    }

    [Fact]
    public void RefusesInvoicingAccountsOfTheWrongType()
    {
        var settings = InvoicingSettings() with
        {
            Invoicing = InvoiceTerms() with { SalesAccountNumber = Receivables, ReceivablesAccountNumber = Sales },
        };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.NotARevenueAccount, SettingsPart.Invoicing, AccountNumber: Receivables),
                new SettingsError(SettingsErrorKind.NotAnAssetAccount, SettingsPart.Invoicing, AccountNumber: Sales),
            ],
            CompanySettingsValidator.Validate(settings, InvoicingChart()));
    }

    [Fact]
    public void OffersOnlyTheActiveAccountsOfAFittingTypeForTheInvoices()
    {
        var chart = new ChartOfAccounts(
        [
            .. InvoicingChart().Accounts,
            new Account("1710", "Kundfordringar förr", AccountType.Asset, isActive: false),
            new Account("3010", "Försäljning förr", AccountType.Revenue, isActive: false),
        ]);

        Assert.Equal([Sales], InvoiceSettings.SalesAccountsIn(chart).Select(account => account.Number));
        Assert.Equal([Receivables, InputVat, Bank], InvoiceSettings.ReceivablesAccountsIn(chart).Select(account => account.Number));
    }

    [Fact]
    public void OffersAnAccountAddedFromTheInvoicingInTheListItWasAddedFrom()
    {
        var sales = AddedAccount("3010", InvoiceSettings.NewSalesAccount);
        var receivables = AddedAccount("1710", InvoiceSettings.NewReceivablesAccount);
        var chart = new ChartOfAccounts([.. Accounts(), sales, receivables]);

        Assert.Contains(sales, InvoiceSettings.SalesAccountsIn(chart));
        Assert.Contains(receivables, InvoiceSettings.ReceivablesAccountsIn(chart));

        static Account AddedAccount(string number, (AccountType Type, StatementLine Line) kind) =>
            new(number, "Nytt konto", kind.Type, line: kind.Line);
    }

    [Fact]
    public void RefusesToRemoveTheAccountOfTheReceivablesWhileTheInvoicingUsesIt()
    {
        Assert.Equal(
            [new SettingsError(SettingsErrorKind.UnknownAccount, SettingsPart.Invoicing, AccountNumber: Receivables)],
            CompanySettingsValidator.ChartChangeErrors(InvoicingSettings(), InvoicingChart(), Chart()));
    }
}
