using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// What the vouchers page works with: the file, and what it reads from the file when it opens, which is the fiscal
/// year that vouchers are booked in, the accounts and the settings. Nothing on the page changes those, so they are
/// read once. The one exception is the templates in the settings, which the Kvitto tab reads again when it saves one.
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
        AccountChoices = AccountChoice.ActiveIn(Chart);
    }

    public BookkeepingFile File { get; }

    /// <summary>The window where the user chooses a document to attach.</summary>
    public IFileDialogs Dialogs { get; }

    public FiscalYear Year { get; }

    public ChartOfAccounts Chart { get; }

    public CompanySettings Settings { get; }

    /// <summary>The accounts that new vouchers can use: the active ones.</summary>
    public IReadOnlyList<AccountChoice> AccountChoices { get; }

    /// <summary>The year's vouchers, as they are in the file now.</summary>
    public IReadOnlyLedger Ledger() => File.Ledger(Year);
}
