using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Core.Tests;

public class CompanySettingsTests
{
    [Fact]
    public void RefusesATemplateWithoutANameOrWithTheNameOfAnother()
    {
        var settings = Settings() with { Templates = [ServiceTemplate("Molntjänst"), ServiceTemplate(" "), ServiceTemplate(" MOLNTJÄNST ")] };

        Assert.Equal(
            [
                new SettingsError(SettingsErrorKind.MissingTemplateName, TemplateIndex: 1),
                new SettingsError(SettingsErrorKind.DuplicateTemplateName, TemplateIndex: 2),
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
                new SettingsError(SettingsErrorKind.UnknownAccount, "6999", TemplateIndex: 0),
                new SettingsError(SettingsErrorKind.InactiveAccount, RetiredAccount, TemplateIndex: 1),
            ],
            CompanySettingsValidator.Validate(settings, Chart()));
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
        Assert.Equal(changed, saved.TemplateNamed("MOLNTJÄNST"));
        Assert.Equal(ServiceTemplate("Molntjänst"), settings.Templates[0]);
    }

    [Fact]
    public void ATemplateWithANewNameIsSavedLast()
    {
        var settings = Settings() with { Templates = [ServiceTemplate("Molntjänst")] };

        var saved = settings.WithTemplate(ServiceTemplate("Webbhotell"));

        Assert.Equal(["Molntjänst", "Webbhotell"], saved.Templates.Select(template => template.Name));
        Assert.Null(settings.TemplateNamed("Webbhotell"));
    }
}
