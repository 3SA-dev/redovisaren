using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Invoicing;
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
        var invoicing = ReadInvoicing();
        var settings = Query(
            "SELECT name, business_id, input_vat_account, output_vat_account FROM company",
            row => new CompanySettings(
                row.GetString(0),
                row.IsDBNull(1) ? null : row.GetString(1),
                new VatAccounts(row.GetString(2), row.GetString(3)),
                methods,
                templates,
                invoicing));
        return settings.SingleOrDefault()
            ?? throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, "The file has no company settings.");
    }

    /// <summary>Replaces the company settings. On errors nothing is written.</summary>
    /// <returns>Everything that is wrong with the new settings (see <see cref="CompanySettingsValidator.Validate"/>).</returns>
    public IReadOnlyList<SettingsError> UpdateSettings(CompanySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteIfNoErrors(CompanySettingsValidator.Validate(settings, Chart()), transaction => ReplaceSettings(transaction, settings));
    }

    /// <summary>
    /// Saves a template made from a receipt, in place of the template with the same name or after the others (see
    /// <see cref="CompanySettings.WithTemplate"/>). On errors nothing is written.
    /// </summary>
    /// <returns>
    /// What is wrong with the template itself (see <see cref="CompanySettingsValidator.TemplateErrors"/>). What was
    /// already wrong with the rest of the settings, such as a template saved before its VAT code had to fit its account,
    /// does not stop it.
    /// </returns>
    public IReadOnlyList<SettingsError> SaveTemplate(EntryTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        var settings = Settings().WithTemplate(template);
        var errors = CompanySettingsValidator.TemplateErrors(settings, Chart(), template.Name);
        return WriteIfNoErrors(errors, transaction => ReplaceSettings(transaction, settings));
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

    /// <summary>
    /// The settings for invoices, or null until the owner fills them in. A file from before invoices has none: until it
    /// is upgraded when it is opened, and for good when it is a copy that is only read.
    /// </summary>
    private InvoiceSettings? ReadInvoicing()
    {
        if (!FileHas(Schema.FirstVersionWithInvoices))
        {
            return null;
        }

        return Query(
            """
            SELECT address, iban, bic, payment_term_days, sales_account, receivables_account, first_number, contact
            FROM invoicing
            """,
            row => new InvoiceSettings(
                row.GetString(0),
                row.GetString(1),
                row.IsDBNull(2) ? null : row.GetString(2),
                row.GetInt32(3),
                row.GetString(4),
                row.GetString(5),
                row.GetInt32(6),
                row.IsDBNull(7) ? null : row.GetString(7)))
            .SingleOrDefault();
    }

    private void ReplaceSettings(SqliteTransaction transaction, CompanySettings settings)
    {
        Execute(transaction, "DELETE FROM entry_template; DELETE FROM payment_method; DELETE FROM company; DELETE FROM invoicing;");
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

        if (settings.Invoicing is { } invoicing)
        {
            InsertInvoicing(transaction, invoicing);
        }
    }

    private void InsertInvoicing(SqliteTransaction transaction, InvoiceSettings invoicing) => Execute(
        transaction,
        """
        INSERT INTO invoicing (id, address, iban, bic, payment_term_days, sales_account, receivables_account, first_number, contact)
        VALUES (1, $address, $iban, $bic, $days, $sales, $receivables, $first, $contact)
        """,
        ("$address", invoicing.Address),
        ("$iban", invoicing.Iban),
        ("$bic", invoicing.Bic),
        ("$days", invoicing.PaymentTermDays),
        ("$sales", invoicing.SalesAccountNumber),
        ("$receivables", invoicing.ReceivablesAccountNumber),
        ("$first", invoicing.FirstNumber),
        ("$contact", invoicing.Contact));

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
    /// Makes a change if there are no errors, and returns the errors. Each kind of change decides which errors in the
    /// company settings it answers for.
    /// </summary>
    private IReadOnlyList<SettingsError> WriteIfNoErrors(IReadOnlyList<SettingsError> errors, Action<SqliteTransaction> change)
    {
        if (errors.Count == 0)
        {
            Write(change);
        }

        return errors;
    }
}
