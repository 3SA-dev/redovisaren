using System.Globalization;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A copy that the user chose to restore: what it holds, so that the user can see that it is the right one, and the
/// button that saves it as a new bookkeeping file.
/// </summary>
public sealed class RestoreViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    /// <param name="copyPath">The copy, which is only read.</param>
    /// <param name="summary">What the copy holds, which the copy was checked for when it was read.</param>
    public RestoreViewModel(MainViewModel main, string copyPath, FileSummary summary)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(summary);
        _main = main;
        CopyPath = copyPath;
        TakenAt = Texts.DateAndTime(BackupFolder.TakenAt(copyPath));
        CompanyName = summary.CompanyName;
        Periods = Texts.Periods(summary.FiscalYears);
        Vouchers = summary.LatestVoucherDate is { } latest
            ? Texts.Format(Strings.RestoreVoucherCount, summary.VoucherCount, DateText.Format(latest))
            : Strings.RestoreNoVouchers;
        Documents = summary.DocumentCount.ToString(CultureInfo.CurrentCulture);
        SaveCommand = new RelayCommand(Restore);
        CancelCommand = new RelayCommand(main.ShowStart);
    }

    public string CopyPath { get; }

    /// <summary>When the copy was made, as the Backup page lists it.</summary>
    public string TakenAt { get; }

    public string CompanyName { get; }

    public string Periods { get; }

    /// <summary>How many vouchers the copy has, and the date of the latest one.</summary>
    public string Vouchers { get; }

    /// <summary>How many documents the copy has, also those that wait in the inbox.</summary>
    public string Documents { get; }

    /// <summary>Why the copy was not restored, said next to the buttons.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Saves the copy as a new bookkeeping file.</summary>
    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    private void Restore() => Problem = _main.SaveNewFile(
        CompanyName,
        path => _main.Busy.Run(Strings.Restoring, () => BookkeepingFile.Restore(CopyPath, path)));
}
