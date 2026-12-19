using Microsoft.Data.Sqlite;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Core.Vat;
using static Redovisaren.Storage.Tests.TestFiles;
using static Redovisaren.Tests.TestBooks;

namespace Redovisaren.Storage.Tests;

public sealed class BookkeepingFileTests : IDisposable
{
    private const int VersionBeforeTemplates = Schema.FirstVersionWithTemplates - 1;
    private const int VersionBeforeStatementLines = Schema.FirstVersionWithStatementLines - 1;

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ReopensWithExactlyTheBooksThatWereWritten()
    {
        IReadOnlyList<Voucher> written = [];
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 500m), (OwnerLoan, -500m))));
            Assert.True(file.BookWithReceipt(PurchaseWithVat()).Succeeded);
            Assert.True(file.BookCorrection(Year2026(), 1, new DateOnly(2026, 3, 16), "Rättelse av ver. 1").Succeeded);
            written = file.Ledger(Year2026()).Vouchers;
        });

        using var reopened = BookkeepingFile.Open(path);
        var ledger = reopened.Ledger(Year2026());

        Assert.Equal(2, written.Count);
        Assert.Equivalent(written, ledger.Vouchers, strict: true);
        Assert.Equal(Euros(500m), ledger.OpeningBalances[Bank]);
        Assert.Equivalent(Settings(), reopened.Settings(), strict: true);
        Assert.Equivalent(Accounts(), reopened.Chart().Accounts, strict: true);
        Assert.Equal([Year2026()], reopened.FiscalYears());
    }

    [Fact]
    public void NumberingContinuesAfterReopening()
    {
        var path = CreateAndClose(_folder, file => file.BookWithReceipt(PurchaseWithVat()));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equal(2, reopened.BookWithReceipt(PurchaseWithVat()).Voucher!.Number);
    }

    [Fact]
    public void ARefusedVoucherLeavesNothingInTheFile()
    {
        var path = CreateAndClose(_folder, file => Assert.False(file.BookWithReceipt(Unbalanced()).Succeeded));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Empty(reopened.Ledger(Year2026()).Vouchers);

        // The receipt was stored before the booking, and it waits in the inbox without a link.
        Assert.Single(reopened.Inbox());
    }

    [Theory]
    [InlineData("UPDATE voucher SET description = 'Ändrad'")]
    [InlineData("DELETE FROM voucher")]
    [InlineData("UPDATE voucher_line SET amount_cents = amount_cents + 1")]
    [InlineData("DELETE FROM voucher_line")]
    [InlineData("INSERT INTO voucher_line VALUES (1, 1, 99, '7600', 100, NULL, NULL, NULL)")]
    [InlineData("INSERT INTO voucher VALUES (1, 5, '2026-03-01', 'Lucka', NULL, '2026-03-01')")]
    [InlineData("BEGIN; INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL); INSERT INTO voucher VALUES (1, 2, '2026-03-01', 'Obalans', NULL, '2026-03-01'); COMMIT;")]
    [InlineData("DELETE FROM voucher_attachment")]
    [InlineData("DELETE FROM attachment")]
    [InlineData("UPDATE attachment SET data = x'00'")]
    [InlineData("UPDATE account SET number = '7601' WHERE number = '7600'")]
    [InlineData("UPDATE account SET type = 'Revenue' WHERE number = '7600'")]
    [InlineData("UPDATE account SET type = 'Expense' WHERE number = '1910'")]
    [InlineData("DELETE FROM account WHERE number = '7600'")]
    [InlineData("DELETE FROM account WHERE number = '1910'")]
    public void TheFileItselfRefusesChangesThatBreakTheBookkeepingRules(string sql)
    {
        var path = CreateAndClose(_folder, file =>
        {
            Assert.Empty(file.SetOpeningBalances(Year2026(), Balances((Bank, 100m), (OwnerLoan, -100m))));
            var receipt = file.AddAttachment("kvitto.jpg", [1, 2, 3]);
            Assert.True(file.Book(Year2026(), PurchaseWithVat(), [receipt.Attachment.Id]).Succeeded);
        });

        using var raw = RawConnection(path);

        Assert.Throws<SqliteException>(() => RawExecute(raw, sql));
    }

    [Fact]
    public void ALockedYearStaysLockedAndTakesNoVouchersOrDocuments()
    {
        long receiptId = 0;
        var path = CreateAndClose(_folder, file =>
        {
            file.BookWithReceipt(PurchaseWithVat());
            file.LockFiscalYear(Year2026());
            receiptId = file.AddAttachment("kvitto.pdf", [7]).Attachment.Id;

            Assert.Contains(file.Book(Year2026(), PurchaseWithVat(), [receiptId]).Errors, e => e.Kind == VoucherErrorKind.FiscalYearLocked);
            Assert.Throws<InvalidOperationException>(() => file.AttachToVoucher(Year2026(), 1, receiptId));
        });

        using (var raw = RawConnection(path))
        {
            Assert.Throws<SqliteException>(() => RawExecute(raw, "UPDATE fiscal_year SET is_locked = 0"));
            Assert.Throws<SqliteException>(() => RawExecute(raw, """
                BEGIN;
                INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL);
                INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -100, NULL, NULL, NULL);
                INSERT INTO voucher VALUES (1, 2, '2026-05-01', 'Sent', NULL, '2026-05-01');
                COMMIT;
                """));
            Assert.Throws<SqliteException>(() => RawExecute(raw, $"INSERT INTO voucher_attachment (fiscal_year_id, voucher_number, attachment_id) VALUES (1, 1, {receiptId})"));
        }

        using var reopened = BookkeepingFile.Open(path);

        Assert.True(Assert.Single(reopened.FiscalYears()).IsLocked);
        Assert.Single(reopened.Ledger(Year2026()).Vouchers);
        Assert.Equal([receiptId], reopened.Inbox().Select(a => a.Id));
    }

    [Fact]
    public void AFileCanOnlyBeOpenInOnePlaceAtATime()
    {
        var path = CreateAndClose(_folder, created => Assert.Equal(BookkeepingFileErrorKind.InUse, ErrorKindOf(() => BookkeepingFile.Open(created.Path))));

        using var opened = BookkeepingFile.Open(path);

        Assert.Equal(BookkeepingFileErrorKind.InUse, ErrorKindOf(() => BookkeepingFile.Open(path)));
    }

    [Fact]
    public void AFileThatAnotherProgramIsReadingCannotBeOpened()
    {
        var path = CreateAndClose(_folder, _ => { });
        using var otherProgram = RawConnection(path);
        RawExecute(otherProgram, "BEGIN; SELECT count(*) FROM account;");

        Assert.Equal(BookkeepingFileErrorKind.InUse, ErrorKindOf(() => BookkeepingFile.Open(path)));
    }

    [Fact]
    public void RefusesAFileThatIsNotABookkeepingFileAndLeavesItAsItWas()
    {
        var text = _folder.File("anteckningar" + BookkeepingFile.Extension);
        File.WriteAllText(text, "Det här är ingen bokföring.");
        var otherDatabase = _folder.File("annan.db");
        using (var raw = RawConnection(otherDatabase))
        {
            RawExecute(raw, "PRAGMA journal_mode = WAL; CREATE TABLE t (x INTEGER);");
        }

        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Open(text)));
        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Open(otherDatabase)));

        Assert.Equal("Det här är ingen bokföring.", File.ReadAllText(text));
        using var check = RawConnection(otherDatabase);
        using var journalMode = check.CreateCommand();
        journalMode.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", journalMode.ExecuteScalar());
    }

    [Theory]
    [InlineData("DROP TABLE payment_method")]
    [InlineData("UPDATE fiscal_year SET start_date = '2026-02-30'")]
    [InlineData("UPDATE account SET name = char(9) WHERE number = '7600'")]
    [InlineData("PRAGMA user_version = 0")]
    [InlineData("INSERT INTO opening_balance VALUES (1, '1910', 9223372036854775807), (1, '2330', 1)")]
    public void RefusesADamagedFile(string damage)
    {
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, damage);
        }

        Assert.Equal(BookkeepingFileErrorKind.NotABookkeepingFile, ErrorKindOf(() => BookkeepingFile.Open(path)));
    }

    [Fact]
    public void RefusesAFileFromANewerVersionOfTheProgramAndLeavesItAsItWas()
    {
        var path = CreateAndClose(_folder, _ => { });
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, $"PRAGMA user_version = {Schema.Version + 1}");
        }

        Assert.Equal(BookkeepingFileErrorKind.NewerVersion, ErrorKindOf(() => BookkeepingFile.Open(path)));
        Assert.Equal(BookkeepingFileErrorKind.NewerVersion, ErrorKindOf(() => BookkeepingFile.ReadCopy(path)));
        Assert.Equal(Schema.Version + 1, VersionOf(path));
    }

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
    public void RefusesAWriteProtectedFileBeforeAnythingIsBooked()
    {
        var path = CreateAndClose(_folder, _ => { });
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.SkipWhen(CanWrite(path), "This user can write to write-protected files, as root can on Linux, so the case cannot be made here.");

            Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => BookkeepingFile.Open(path)));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void RefusesBooksThatWereChangedBehindTheProgramsBack()
    {
        var path = CreateAndClose(_folder, file => file.BookWithReceipt(PurchaseWithVat()));

        // Another tool removes the file's own protection and adds a voucher that does not balance.
        using (var raw = RawConnection(path))
        {
            RawExecute(raw, """
                BEGIN;
                DROP TRIGGER voucher_lines_balance;
                INSERT INTO voucher_line VALUES (1, 2, 1, '7600', 100, NULL, NULL, NULL);
                INSERT INTO voucher_line VALUES (1, 2, 2, '2330', -90, NULL, NULL, NULL);
                INSERT INTO voucher VALUES (1, 2, '2026-04-01', 'Obalans', NULL, '2026-04-01');
                COMMIT;
                """);
        }

        var error = Assert.Throws<BookkeepingFileException>(() => BookkeepingFile.Open(path));

        Assert.Equal(BookkeepingFileErrorKind.InvalidBooks, error.Kind);
        Assert.Equal(2, error.BrokenRule?.VoucherNumber);
    }

    [Fact]
    public void NoNewFileBackupOrRestoreOverwritesAFile()
    {
        var existing = _folder.File("finns" + BookkeepingFile.Extension);
        File.WriteAllText(existing, "viktigt");
        using var file = CreateFile(_folder);
        var copy = _folder.File("kopia" + BackupFolder.Extension);
        file.BackupTo(copy);

        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => CreateFile(existing)));
        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => file.BackupTo(existing)));
        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => file.BackupTo(file.Path)));
        Assert.Equal(BookkeepingFileErrorKind.AlreadyExists, ErrorKindOf(() => BookkeepingFile.Restore(copy, existing)));

        Assert.Equal("viktigt", File.ReadAllText(existing));
    }

    [Fact]
    public void ReportsAFolderWhereNoFileCanBeMade()
    {
        var path = System.IO.Path.Combine(_folder.Path, "saknas", "bolaget" + BookkeepingFile.Extension);

        Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => CreateFile(path)));
    }

    [Fact]
    public void ReportsAFileThatCannotBeWrittenAndLeavesNoHalfMadeFile()
    {
        // A folder where SQLite keeps the journal stops the writing after the file is made. Unlike a
        // write-protected file, it stops root too.
        var path = _folder.File("ny" + BookkeepingFile.Extension);
        var backup = _folder.File("backup" + BookkeepingFile.Extension);
        Directory.CreateDirectory(path + "-journal");
        Directory.CreateDirectory(backup + "-journal");
        using var file = CreateFile(_folder);

        Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => CreateFile(path)));
        Assert.Equal(BookkeepingFileErrorKind.NoAccess, ErrorKindOf(() => file.BackupTo(backup)));

        Assert.False(File.Exists(path));
        Assert.False(File.Exists(backup));
    }

    [Fact]
    public void ReportsAMissingFile()
    {
        Assert.Equal(BookkeepingFileErrorKind.NotFound, ErrorKindOf(() => BookkeepingFile.Open(_folder.File("saknas" + BookkeepingFile.Extension))));
    }

    [Fact]
    public void LeavesNoFileBehindWhenTheSettingsAreWrong()
    {
        var path = _folder.File("fel" + BookkeepingFile.Extension);
        var wrong = Settings() with { PaymentMethods = [new PaymentMethod("Kassa", "1000")] };

        Assert.Throws<ArgumentException>(() => BookkeepingFile.Create(path, wrong, Accounts(), Year2026()));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void RefusesAVoucherWithoutADocument()
    {
        var path = CreateAndClose(_folder, file => Assert.Throws<ArgumentException>(() => file.Book(Year2026(), PurchaseWithVat(), [])));

        using var reopened = BookkeepingFile.Open(path);

        Assert.Empty(reopened.Ledger(Year2026()).Vouchers);
    }

    [Fact]
    public void ReceiptsWaitInTheInboxUntilTheyAreBooked()
    {
        using var file = CreateFile(_folder);
        var receipt = file.AddAttachment("kvitto.pdf", [10, 20, 30]);
        Assert.Equal([receipt.Attachment.Id], file.Inbox().Select(a => a.Id));

        file.Book(Year2026(), PurchaseWithVat(), [receipt.Attachment.Id]);

        Assert.Empty(file.Inbox());
        var attached = Assert.Single(file.AttachmentsOf(Year2026(), 1));
        Assert.Equal([new VoucherReference(Year2026().Start, 1)], attached.Vouchers);
        Assert.Equal([10, 20, 30], file.ReadAttachment(attached.Id));
    }

    [Fact]
    public void AReceiptFoundLaterCanBeLinkedToABookedVoucher()
    {
        using var file = CreateFile(_folder);
        var statement = file.AddAttachment("kontoutdrag.pdf", [1, 2, 3]).Attachment;
        file.Book(Year2026(), PurchaseWithVat(), [statement.Id]);
        var receipt = file.AddAttachment("kvitto.pdf", [4, 5, 6]);

        file.AttachToVoucher(Year2026(), 1, receipt.Attachment.Id);

        Assert.Empty(file.Inbox());
        Assert.Equal([statement.Id, receipt.Attachment.Id], file.AttachmentsOf(Year2026(), 1).Select(a => a.Id));
        Assert.Throws<ArgumentException>(() => file.AttachToVoucher(Year2026(), 1, receipt.Attachment.Id));
    }

    [Fact]
    public void TheSameReceiptIsStoredOnlyOnceAndPointsToItsVouchers()
    {
        using var file = CreateFile(_folder);
        var first = file.AddAttachment("kvitto.jpg", [1, 2, 3]);
        file.Book(Year2026(), PurchaseWithVat(), [first.Attachment.Id]);

        var again = file.AddAttachment("samma-kvitto.jpg", [1, 2, 3]);

        Assert.True(again.AlreadyExisted);
        Assert.Equal(first.Attachment.Id, again.Attachment.Id);
        Assert.Equal([new VoucherReference(Year2026().Start, 1)], again.Attachment.Vouchers);
    }

    [Fact]
    public void AReceiptCanBeBookedAgainAfterACorrection()
    {
        using var file = CreateFile(_folder);
        var receipt = file.AddAttachment("kvitto.jpg", [1, 2, 3]).Attachment;
        file.Book(Year2026(), PurchaseWithVat(), [receipt.Id]);
        file.BookCorrection(Year2026(), 1, new DateOnly(2026, 3, 20), "Rättelse av ver. 1: fel belopp");

        Assert.True(file.Book(Year2026(), PurchaseWithVat(), [receipt.Id]).Succeeded);

        Assert.Equal(receipt.Id, Assert.Single(file.AttachmentsOf(Year2026(), 3)).Id);
        Assert.Equal([1, 3], file.FindAttachment(receipt.Id)!.Vouchers.Select(v => v.Number));
        Assert.Empty(file.AttachmentsOf(Year2026(), 2));
    }

    [Fact]
    public void AReceiptCanBeRemovedFromTheInboxButNotFromAVoucher()
    {
        using var file = CreateFile(_folder);
        var stray = file.AddAttachment("fel-bild.jpg", [9]);
        var receipt = file.AddAttachment("kvitto.jpg", [1]);
        file.Book(Year2026(), PurchaseWithVat(), [receipt.Attachment.Id]);

        file.RemoveFromInbox(stray.Attachment.Id);

        Assert.Null(file.FindAttachment(stray.Attachment.Id));
        Assert.Throws<ArgumentException>(() => file.RemoveFromInbox(receipt.Attachment.Id));
        Assert.NotNull(file.FindAttachment(receipt.Attachment.Id));
    }

    [Fact]
    public void ABackupIsACompleteFileThatOpens()
    {
        using var file = CreateFile(_folder);
        file.BookWithReceipt(PurchaseWithVat());
        var backup = _folder.File("backup" + BookkeepingFile.Extension);

        file.BackupTo(backup);

        using var copy = BookkeepingFile.Open(backup);
        Assert.Equivalent(file.Ledger(Year2026()).Vouchers, copy.Ledger(Year2026()).Vouchers, strict: true);
    }

    [Fact]
    public void AnInactiveAccountKeepsItsOldVouchersButTakesNoNewOnes()
    {
        var draft = new VoucherDraft(new(2026, 2, 1), "Program", [Line("7700", 5.00m), Line(OwnerLoan, -5.00m)]);
        var path = CreateAndClose(_folder, file =>
        {
            file.AddAccount(new Account("7700", "Programvara", AccountType.Expense));
            Assert.True(file.BookWithReceipt(draft).Succeeded);

            Assert.Empty(file.UpdateAccount("7700", new Account("7700", "Programvara (gammalt)", AccountType.Expense, isActive: false)));

            Assert.Contains(file.BookWithReceipt(draft).Errors, e => e.Kind == VoucherErrorKind.InactiveAccount);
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
                e => e is { Kind: SettingsErrorKind.InactiveAccount, AccountNumber: InputVat });
            Assert.Contains(
                file.UpdateSettings(Settings() with { PaymentMethods = [new PaymentMethod("Gammal kassa", RetiredAccount)] }),
                e => e is { Kind: SettingsErrorKind.InactiveAccount, PaymentMethodIndex: 0 });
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
            Assert.True(file.BookWithReceipt(Purchase(5.00m)).Succeeded);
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
                e => e is { Kind: SettingsErrorKind.UnknownAccount, AccountNumber: OwnerLoan, PaymentMethodIndex: 1 });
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
                e => e is { Kind: SettingsErrorKind.InactiveAccount, AccountNumber: "6820", TemplateIndex: 0 });
            Assert.Contains(
                file.RemoveAccount("6820"),
                e => e is { Kind: SettingsErrorKind.UnknownAccount, AccountNumber: "6820", TemplateIndex: 0 });
        });

        using var reopened = BookkeepingFile.Open(path);
        var template = Assert.Single(reopened.Settings().Templates);

        Assert.Equal(("6820", "2350"), (template.AccountNumber, template.CounterAccountNumber));
        Assert.True(reopened.Chart().TryGet("6820", out var account) && account.IsActive);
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
            Assert.Contains(file.UpdateSettings(changed with { CompanyName = " " }), e => e.Kind == SettingsErrorKind.MissingCompanyName);
        });

        using var reopened = BookkeepingFile.Open(path);

        Assert.Equivalent(changed, reopened.Settings(), strict: true);
    }

    [Fact]
    public void TheNamesStoredInTheFileStayTheSame()
    {
        // The file stores these values by name, and it must stay readable for many years. Renaming
        // one in the code would make every existing file unreadable. Adding a new name is fine.
        Assert.Equal(["Asset", "Liability", "Equity", "Revenue", "Expense"], Enum.GetNames<AccountType>());
        Assert.Equal(["None", "DomesticPurchase", "DomesticSale", "ForeignServicePurchase"], Enum.GetNames<VatCode>());
        Assert.Equal(["Base", "InputVat", "OutputVat"], Enum.GetNames<VatLineRole>());
        Assert.Equal(["General", "Reduced", "Lowest"], Enum.GetNames<VatRateKind>());
        Assert.Equal(
            [
                "NetTurnover", "ChangeInInventories", "WorkForOwnUse", "OtherOperatingIncome", "MaterialsAndServices", "PersonnelExpenses",
                "DepreciationAndImpairment", "OtherOperatingExpenses", "FinancialIncomeAndExpenses", "Appropriations", "IncomeTax",
                "OtherDirectTaxes", "IntangibleAssets", "TangibleAssets", "Investments", "Inventories", "Receivables", "Securities",
                "CashAndBank", "ShareCapital", "SharePremiumFund", "RevaluationFund", "OtherFunds", "RetainedEarnings",
                "AccumulatedAppropriations", "Provisions", "LongTermLiabilities", "ShortTermLiabilities",
            ],
            Enum.GetNames<StatementLine>());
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

    private static bool CanWrite(string path)
    {
        try
        {
            File.Open(path, FileMode.Open, FileAccess.Write).Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
