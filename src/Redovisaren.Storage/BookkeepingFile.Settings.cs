using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;

namespace Redovisaren.Storage;

// The company settings and the entry templates.
public sealed partial class BookkeepingFile
{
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

    /// <summary>Replaces the company settings. On errors nothing is written.</summary>
    /// <returns>What the new settings break that the settings in the file did not already break.</returns>
    public IReadOnlyList<SettingsError> UpdateSettings(CompanySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteIfSettingsHold(settings, Chart(), transaction => ReplaceSettings(transaction, settings));
    }

    /// <summary>
    /// The templates, in the order they were saved. A file from before templates has none: until it is upgraded when it
    /// is opened, and for good when it is a copy that is only read.
    /// </summary>
    private List<EntryTemplate> ReadTemplates()
    {
        if (!FileHas(Schema.FirstVersionWithTemplates))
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

    /// <summary>
    /// Makes a change unless it breaks the company settings, with the chart as it will be. Returns what it would break.
    /// What was already wrong before the change does not stop it: a template saved before its VAT code had to fit its
    /// account would otherwise stop every change to the settings and the chart, with a message about something else.
    /// </summary>
    private List<SettingsError> WriteIfSettingsHold(CompanySettings settings, ChartOfAccounts chart, Action<SqliteTransaction> change)
    {
        var wrongAlready = CompanySettingsValidator.Validate(Settings(), Chart());
        var errors = CompanySettingsValidator.Validate(settings, chart)
            .Where(error => !wrongAlready.Contains(error))
            .ToList();
        if (errors.Count == 0)
        {
            Write(change);
        }

        return errors;
    }
}
