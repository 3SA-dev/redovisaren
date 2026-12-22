using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Entries;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// What the vouchers page works with, and the invoices page, which books an invoice's sale as a voucher: the file, and
/// what it reads from the file when it opens, which is the fiscal year that vouchers are booked in, the accounts and the
/// settings. Nothing on the pages changes those, apart from the templates in the settings, so they are read once. The
/// vouchers and the templates are read when they are needed.
/// </summary>
public sealed class VoucherBooks
{
    public VoucherBooks(BookkeepingFile file, IFileDialogs dialogs)
    {
        File = file;
        Dialogs = dialogs;

        Year = file.CurrentFiscalYear();
        Chart = file.Chart();
        Settings = file.Settings();
        AccountChoices = AccountChoice.Of(Chart.ActiveAccounts);
    }

    public BookkeepingFile File { get; }

    /// <summary>The window where the user chooses a document to attach.</summary>
    public IFileDialogs Dialogs { get; }

    public FiscalYear Year { get; }

    public ChartOfAccounts Chart { get; }

    public CompanySettings Settings { get; }

    /// <summary>The accounts that new vouchers can use: the active ones.</summary>
    public IReadOnlyList<Choice<string>> AccountChoices { get; }

    /// <summary>The year's vouchers, as they are in the file now.</summary>
    public IReadOnlyLedger Ledger() => File.Ledger(Year);

    /// <summary>The templates for receipts, as they are in the file now.</summary>
    public IReadOnlyList<EntryTemplate> Templates() => File.Settings().Templates;
}
