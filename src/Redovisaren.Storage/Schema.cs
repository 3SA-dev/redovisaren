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

    /// <summary>Raised when the tables change; older files are then upgraded when opened.</summary>
    public const int Version = 1;

    public const string CreateTables = """
        CREATE TABLE file_info (
            key   TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );

        CREATE TABLE account (
            number    TEXT PRIMARY KEY,
            name      TEXT NOT NULL,
            type      TEXT NOT NULL CHECK (type IN ('Asset', 'Liability', 'Equity', 'Revenue', 'Expense')),
            is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1))
        );

        CREATE TABLE company (
            id                 INTEGER PRIMARY KEY CHECK (id = 1),
            name               TEXT NOT NULL,
            business_id        TEXT,
            input_vat_account  TEXT NOT NULL REFERENCES account (number),
            output_vat_account TEXT NOT NULL REFERENCES account (number)
        );

        CREATE TABLE payment_method (
            position       INTEGER PRIMARY KEY,
            name           TEXT NOT NULL,
            account_number TEXT NOT NULL REFERENCES account (number)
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
            line_count      INTEGER NOT NULL CHECK (line_count >= 2),
            booked_at       TEXT NOT NULL,
            PRIMARY KEY (fiscal_year_id, number)
        );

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
        );

        CREATE TABLE attachment (
            id           INTEGER PRIMARY KEY,
            file_name    TEXT NOT NULL,
            content_type TEXT NOT NULL,
            sha256       TEXT NOT NULL UNIQUE,
            data         BLOB NOT NULL,
            added_at     TEXT NOT NULL
        );

        CREATE TABLE voucher_attachment (
            fiscal_year_id INTEGER NOT NULL,
            voucher_number INTEGER NOT NULL,
            attachment_id  INTEGER NOT NULL UNIQUE REFERENCES attachment (id),
            PRIMARY KEY (fiscal_year_id, voucher_number, attachment_id),
            FOREIGN KEY (fiscal_year_id, voucher_number) REFERENCES voucher (fiscal_year_id, number)
        );

        -- Account numbers never change; to renumber, add a new account and make the old one inactive.
        CREATE TRIGGER account_number_is_fixed BEFORE UPDATE OF number ON account
        BEGIN SELECT RAISE(ABORT, 'An account number cannot change.'); END;

        CREATE TRIGGER account_type_is_fixed_once_used BEFORE UPDATE OF type ON account
        WHEN OLD.type <> NEW.type AND EXISTS (SELECT 1 FROM voucher_line WHERE account_number = OLD.number)
        BEGIN SELECT RAISE(ABORT, 'The type of a used account cannot change.'); END;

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

        -- Vouchers: added in number order, never in a locked year, never changed or removed.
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

        -- A voucher is sealed once it has the number of lines it was booked with.
        CREATE TRIGGER voucher_line_only_while_booking BEFORE INSERT ON voucher_line
        WHEN (SELECT COUNT(*) FROM voucher_line WHERE fiscal_year_id = NEW.fiscal_year_id AND voucher_number = NEW.voucher_number)
             >= (SELECT line_count FROM voucher WHERE fiscal_year_id = NEW.fiscal_year_id AND number = NEW.voucher_number)
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot get more lines.'); END;

        CREATE TRIGGER voucher_line_never_changes BEFORE UPDATE ON voucher_line
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot be changed.'); END;

        CREATE TRIGGER voucher_line_never_removed BEFORE DELETE ON voucher_line
        BEGIN SELECT RAISE(ABORT, 'A booked voucher cannot be changed.'); END;

        -- Receipts: the content never changes; a receipt linked to a voucher stays.
        CREATE TRIGGER attachment_never_changes BEFORE UPDATE ON attachment
        BEGIN SELECT RAISE(ABORT, 'A stored document cannot be changed.'); END;

        CREATE TRIGGER attachment_kept_once_linked BEFORE DELETE ON attachment
        WHEN EXISTS (SELECT 1 FROM voucher_attachment WHERE attachment_id = OLD.id)
        BEGIN SELECT RAISE(ABORT, 'A document that belongs to a voucher cannot be removed.'); END;

        CREATE TRIGGER voucher_attachment_never_changes BEFORE UPDATE ON voucher_attachment
        BEGIN SELECT RAISE(ABORT, 'The link between a voucher and its document cannot change.'); END;

        CREATE TRIGGER voucher_attachment_never_removed BEFORE DELETE ON voucher_attachment
        BEGIN SELECT RAISE(ABORT, 'The link between a voucher and its document cannot change.'); END;
        """;
}
