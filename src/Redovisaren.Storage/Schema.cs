namespace Redovisaren.Storage;

/// <summary>
/// The tables of a bookkeeping file. Triggers repeat the bookkeeping rules inside the file, so that
/// a booked voucher cannot be changed or removed even by a mistake in the program (CLAUDE.md rules
/// 7 and 9). The core library checks the same rules before anything is written.
/// </summary>
internal static class Schema
{
    /// <summary>"RDVR": marks a SQLite file as a bookkeeping file.</summary>
    public const int ApplicationId = 0x52445652;

    /// <summary>The oldest version of the tables that the program reads: the version that <see cref="CreateTables"/> makes.</summary>
    public const int OldestVersion = 1;

    /// <summary>The version that added the templates.</summary>
    public const int FirstVersionWithTemplates = 2;

    /// <summary>
    /// The templates for receipts that come back. Like the payment methods, a template follows an account that gets
    /// another number.
    /// </summary>
    private const string AddTemplates = """
        CREATE TABLE entry_template (
            position               INTEGER PRIMARY KEY,
            name                   TEXT NOT NULL,
            account_number         TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE,
            counter_account_number TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE,
            vat_code               TEXT NOT NULL,
            vat_rate_kind          TEXT NOT NULL,
            amount_cents           INTEGER
        );
        """;

    /// <summary>The version that added the line of the bokslut to the accounts.</summary>
    public const int FirstVersionWithStatementLines = 3;

    /// <summary>
    /// The line of a micro-enterprise's bokslut that an account's amounts are shown on, by its name in the core library
    /// (StatementLine). An account without one, such as every account of a file from before this version, has null.
    /// </summary>
    private const string AddStatementLines = "ALTER TABLE account ADD COLUMN statement_line TEXT;";

    /// <summary>The version that added the invoices and the settings for them.</summary>
    public const int FirstVersionWithInvoices = 4;

    /// <summary>
    /// The settings for invoices, which a file has at most one row of, and the invoices. Like the company settings, the
    /// settings follow an account that gets another number. An invoice keeps what the list of invoices shows, and points
    /// to its voucher and to its PDF, which is the voucher's document. The first invoice gets the first number in the
    /// settings and each later one the number after the newest, and a made invoice is never changed or removed, like a
    /// booked voucher (CLAUDE.md rule 7).
    /// </summary>
    private const string AddInvoices = """
        CREATE TABLE invoicing (
            id                  INTEGER PRIMARY KEY CHECK (id = 1),
            address             TEXT NOT NULL,
            iban                TEXT NOT NULL,
            bic                 TEXT,
            payment_term_days   INTEGER NOT NULL,
            sales_account       TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE,
            receivables_account TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE,
            first_number        INTEGER NOT NULL CHECK (first_number >= 1),
            contact             TEXT
        );

        CREATE TABLE invoice (
            number           INTEGER PRIMARY KEY CHECK (number >= 1),
            invoice_date     TEXT NOT NULL,
            delivery_date    TEXT NOT NULL,
            due_date         TEXT NOT NULL,
            customer_name    TEXT NOT NULL,
            customer_address TEXT NOT NULL,
            total_cents      INTEGER NOT NULL CHECK (total_cents > 0),
            fiscal_year_id   INTEGER NOT NULL,
            voucher_number   INTEGER NOT NULL,
            attachment_id    INTEGER NOT NULL REFERENCES attachment (id),
            UNIQUE (fiscal_year_id, voucher_number),
            FOREIGN KEY (fiscal_year_id, voucher_number) REFERENCES voucher (fiscal_year_id, number)
        );

        CREATE TRIGGER invoice_numbers_follow BEFORE INSERT ON invoice
        WHEN NEW.number IS NOT (SELECT COALESCE(MAX(number) + 1, (SELECT first_number FROM invoicing)) FROM invoice)
        BEGIN SELECT RAISE(ABORT, 'Invoice numbers must run without gaps from the first number.'); END;

        CREATE TRIGGER invoice_never_changes BEFORE UPDATE ON invoice
        BEGIN SELECT RAISE(ABORT, 'A made invoice cannot be changed.'); END;

        CREATE TRIGGER invoice_never_removed BEFORE DELETE ON invoice
        BEGIN SELECT RAISE(ABORT, 'A made invoice cannot be removed.'); END;
        """;

    /// <summary>
    /// The steps that each bring the tables one version further, in order, starting from <see cref="CreateTables"/>.
    /// A new file goes through them as an upgraded file does, so that the two always get the same tables. When the
    /// tables change, add a step last and never change an earlier step or <see cref="CreateTables"/>, since files
    /// that went through them exist.
    /// </summary>
    public static readonly IReadOnlyList<string> Upgrades = [AddTemplates, AddStatementLines, AddInvoices];

    /// <summary>The version of the tables after every step in <see cref="Upgrades"/>.</summary>
    public static int Version => OldestVersion + Upgrades.Count;

    /// <summary>The tables of <see cref="OldestVersion"/>.</summary>
    public const string CreateTables = """
        CREATE TABLE file_info (
            key   TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );

        CREATE TABLE account (
            number    TEXT PRIMARY KEY CHECK (number <> '' AND number NOT GLOB '*[^0-9]*'),
            name      TEXT NOT NULL CHECK (trim(name) <> ''),
            type      TEXT NOT NULL CHECK (type IN ('Asset', 'Liability', 'Equity', 'Revenue', 'Expense')),
            is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1))
        );

        -- The company settings follow an account that gets another number (ON UPDATE CASCADE), which
        -- only an unused account can (see the triggers below).
        CREATE TABLE company (
            id                 INTEGER PRIMARY KEY CHECK (id = 1),
            name               TEXT NOT NULL,
            business_id        TEXT,
            input_vat_account  TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE,
            output_vat_account TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE
        );

        CREATE TABLE payment_method (
            position       INTEGER PRIMARY KEY,
            name           TEXT NOT NULL,
            account_number TEXT NOT NULL REFERENCES account (number) ON UPDATE CASCADE
        );

        CREATE TABLE fiscal_year (
            id         INTEGER PRIMARY KEY,
            start_date TEXT NOT NULL UNIQUE,
            end_date   TEXT NOT NULL,
            is_locked  INTEGER NOT NULL DEFAULT 0 CHECK (is_locked IN (0, 1)),
            CHECK (end_date >= start_date)
        );

        CREATE TABLE opening_balance (
            fiscal_year_id INTEGER NOT NULL REFERENCES fiscal_year (id),
            account_number TEXT NOT NULL REFERENCES account (number),
            amount_cents   INTEGER NOT NULL,
            PRIMARY KEY (fiscal_year_id, account_number)
        );

        CREATE TABLE voucher (
            fiscal_year_id  INTEGER NOT NULL REFERENCES fiscal_year (id),
            number          INTEGER NOT NULL CHECK (number >= 1),
            date            TEXT NOT NULL,
            description     TEXT NOT NULL,
            corrects_number INTEGER,
            booked_at       TEXT NOT NULL,
            PRIMARY KEY (fiscal_year_id, number)
        );

        -- The lines of a voucher are written before the voucher itself (see the triggers below), so
        -- the link from a line to its voucher is checked when the transaction ends.
        CREATE TABLE voucher_line (
            fiscal_year_id INTEGER NOT NULL,
            voucher_number INTEGER NOT NULL,
            line_number    INTEGER NOT NULL,
            account_number TEXT NOT NULL REFERENCES account (number),
            amount_cents   INTEGER NOT NULL CHECK (amount_cents <> 0),
            vat_code       TEXT,
            vat_percent    TEXT,
            vat_role       TEXT,
            PRIMARY KEY (fiscal_year_id, voucher_number, line_number),
            FOREIGN KEY (fiscal_year_id, voucher_number) REFERENCES voucher (fiscal_year_id, number)
                DEFERRABLE INITIALLY DEFERRED
        );

        -- The document is the last column, so that reading the other columns, or its length, reads at
        -- most the start of it and never the whole document.
        CREATE TABLE attachment (
            id           INTEGER PRIMARY KEY,
            file_name    TEXT NOT NULL,
            content_type TEXT NOT NULL,
            sha256       TEXT NOT NULL UNIQUE,
            added_at     TEXT NOT NULL,
            data         BLOB NOT NULL
        );

        -- A document can support several vouchers, for example a receipt that is booked again after a
        -- correction, or a bank statement behind several bank fees.
        CREATE TABLE voucher_attachment (
            fiscal_year_id INTEGER NOT NULL,
            voucher_number INTEGER NOT NULL,
            attachment_id  INTEGER NOT NULL REFERENCES attachment (id),
            PRIMARY KEY (fiscal_year_id, voucher_number, attachment_id),
            FOREIGN KEY (fiscal_year_id, voucher_number) REFERENCES voucher (fiscal_year_id, number)
        );

        -- The key finds the documents of a voucher, and this index the vouchers of a document.
        CREATE INDEX voucher_attachment_by_attachment ON voucher_attachment (attachment_id);

        -- The accounts that something is booked on: a voucher line or an opening balance. What is booked
        -- keeps its meaning only if such an account keeps its number and type and stays in the chart.
        CREATE VIEW used_account AS
            SELECT account_number FROM voucher_line
            UNION SELECT account_number FROM opening_balance;

        CREATE TRIGGER account_number_is_fixed_once_used BEFORE UPDATE OF number ON account
        WHEN OLD.number <> NEW.number AND OLD.number IN (SELECT account_number FROM used_account)
        BEGIN SELECT RAISE(ABORT, 'The number of a used account cannot change.'); END;

        CREATE TRIGGER account_type_is_fixed_once_used BEFORE UPDATE OF type ON account
        WHEN OLD.type <> NEW.type AND OLD.number IN (SELECT account_number FROM used_account)
        BEGIN SELECT RAISE(ABORT, 'The type of a used account cannot change.'); END;

        CREATE TRIGGER account_kept_once_used BEFORE DELETE ON account
        WHEN OLD.number IN (SELECT account_number FROM used_account)
        BEGIN SELECT RAISE(ABORT, 'A used account cannot be removed.'); END;

        -- A locked fiscal year stays locked, and its dates cannot move once it has vouchers.
        CREATE TRIGGER fiscal_year_stays_locked BEFORE UPDATE OF is_locked ON fiscal_year
        WHEN OLD.is_locked = 1 AND NEW.is_locked = 0
        BEGIN SELECT RAISE(ABORT, 'A locked fiscal year cannot be unlocked.'); END;

        CREATE TRIGGER fiscal_year_dates_fixed_once_used BEFORE UPDATE OF start_date, end_date ON fiscal_year
        WHEN EXISTS (SELECT 1 FROM voucher WHERE fiscal_year_id = OLD.id)
        BEGIN SELECT RAISE(ABORT, 'The dates of a fiscal year with vouchers cannot change.'); END;

        CREATE TRIGGER opening_balance_insert_unlocked BEFORE INSERT ON opening_balance
        WHEN (SELECT is_locked FROM fiscal_year WHERE id = NEW.fiscal_year_id) = 1
        BEGIN SELECT RAISE(ABORT, 'The fiscal year is locked.'); END;

        CREATE TRIGGER opening_balance_update_unlocked BEFORE UPDATE ON opening_balance
        WHEN (SELECT is_locked FROM fiscal_year WHERE id = OLD.fiscal_year_id) = 1
        BEGIN SELECT RAISE(ABORT, 'The fiscal year is locked.'); END;

        CREATE TRIGGER opening_balance_delete_unlocked BEFORE DELETE ON opening_balance
        WHEN (SELECT is_locked FROM fiscal_year WHERE id = OLD.fiscal_year_id) = 1
        BEGIN SELECT RAISE(ABORT, 'The fiscal year is locked.'); END;

        -- Vouchers: added in number order, never in a locked year, never changed or removed. A voucher
        -- is written after its lines and only if they balance (CLAUDE.md rule 5); after that it is
        -- sealed and gets no more lines.
        CREATE TRIGGER voucher_lines_balance BEFORE INSERT ON voucher
        WHEN (SELECT COUNT(*) < 2 OR SUM(amount_cents) <> 0 FROM voucher_line
              WHERE fiscal_year_id = NEW.fiscal_year_id AND voucher_number = NEW.number)
        BEGIN SELECT RAISE(ABORT, 'A voucher needs at least two lines that balance.'); END;

        CREATE TRIGGER voucher_in_sequence BEFORE INSERT ON voucher
        WHEN NEW.number <> (SELECT COALESCE(MAX(number), 0) + 1 FROM voucher WHERE fiscal_year_id = NEW.fiscal_year_id)
        BEGIN SELECT RAISE(ABORT, 'Voucher numbers must run without gaps.'); END;

        CREATE TRIGGER voucher_not_in_locked_year BEFORE INSERT ON voucher
        WHEN (SELECT is_locked FROM fiscal_year WHERE id = NEW.fiscal_year_id) = 1
        BEGIN SELECT RAISE(ABORT, 'The fiscal year is locked.'); END;

        CREATE TRIGGER voucher_never_changes BEFORE UPDATE ON voucher
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot be changed.'); END;

        CREATE TRIGGER voucher_never_removed BEFORE DELETE ON voucher
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot be removed.'); END;

        CREATE TRIGGER voucher_line_only_before_voucher BEFORE INSERT ON voucher_line
        WHEN EXISTS (SELECT 1 FROM voucher WHERE fiscal_year_id = NEW.fiscal_year_id AND number = NEW.voucher_number)
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot get more lines.'); END;

        CREATE TRIGGER voucher_line_never_changes BEFORE UPDATE ON voucher_line
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot be changed.'); END;

        CREATE TRIGGER voucher_line_never_removed BEFORE DELETE ON voucher_line
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot be changed.'); END;

        -- Documents: the content never changes, a document linked to a voucher stays, and a voucher in a
        -- locked year gets no new documents.
        CREATE TRIGGER attachment_never_changes BEFORE UPDATE ON attachment
        BEGIN SELECT RAISE(ABORT, 'A stored document cannot be changed.'); END;

        CREATE TRIGGER attachment_kept_once_linked BEFORE DELETE ON attachment
        WHEN EXISTS (SELECT 1 FROM voucher_attachment WHERE attachment_id = OLD.id)
        BEGIN SELECT RAISE(ABORT, 'A document that belongs to a voucher cannot be removed.'); END;

        CREATE TRIGGER voucher_attachment_not_in_locked_year BEFORE INSERT ON voucher_attachment
        WHEN (SELECT is_locked FROM fiscal_year WHERE id = NEW.fiscal_year_id) = 1
        BEGIN SELECT RAISE(ABORT, 'The fiscal year is locked.'); END;

        CREATE TRIGGER voucher_attachment_never_changes BEFORE UPDATE ON voucher_attachment
        BEGIN SELECT RAISE(ABORT, 'The link between a voucher and its document cannot change.'); END;

        CREATE TRIGGER voucher_attachment_never_removed BEFORE DELETE ON voucher_attachment
        BEGIN SELECT RAISE(ABORT, 'The link between a voucher and its document cannot change.'); END;
        """;
}
