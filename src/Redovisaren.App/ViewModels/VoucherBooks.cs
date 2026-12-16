using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// What the vouchers page reads from the file when it opens: the fiscal year that vouchers are booked in, the
/// accounts and the settings. Nothing on the page changes them, so they are read once.
/// </summary>
public sealed class VoucherBooks
{
    public VoucherBooks(BookkeepingFile file)
    {
        File = file;

        // Vouchers go in the newest fiscal year. Until the program can add a year, that is the only one.
        Year = file.FiscalYears()[^1];
        Chart = file.Chart();
        Settings = file.Settings();
        AccountChoices = AccountChoice.ActiveIn(Chart);
    }

    public BookkeepingFile File { get; }

    public FiscalYear Year { get; }

    public ChartOfAccounts Chart { get; }

    public CompanySettings Settings { get; }

    /// <summary>The accounts that new vouchers can use: the active ones.</summary>
    public IReadOnlyList<AccountChoice> AccountChoices { get; }

    /// <summary>The year's vouchers, as they are in the file now.</summary>
    public IReadOnlyLedger Ledger() => File.Ledger(Year);
}
