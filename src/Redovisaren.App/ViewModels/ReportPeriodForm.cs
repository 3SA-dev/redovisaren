using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Core.Reports;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The days that the dagbok and the huvudbok show, typed as two dates: the whole fiscal year to begin with, or for
/// example a month, to compare with a bank statement. The two reports share it, so that both show the same days.
/// </summary>
public sealed class ReportPeriodForm : ObservableObject
{
    public ReportPeriodForm(FiscalYear year)
    {
        Year = year;
        Use(ReportPeriod.WholeYear(year));
        ShowCommand = new RelayCommand(Show);
        WholeYearCommand = new RelayCommand(() => Use(ReportPeriod.WholeYear(year)));
    }

    /// <summary>Tells the reports that they are to show other days.</summary>
    public event EventHandler? Changed;

    /// <summary>The fiscal year whose books the reports show.</summary>
    public FiscalYear Year { get; }

    public string From
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string To
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Why the typed dates cannot be shown.</summary>
    public string? Error
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>The days that the reports show. They change only when typed dates are shown.</summary>
    public ReportPeriod Period { get; private set; }

    /// <summary>The days that the reports show, as in "Visar 1.3.2026–31.3.2026."</summary>
    public string Shown => Texts.Format(Strings.ShownPeriod, Texts.Period(Period.Start, Period.End));

    public ICommand ShowCommand { get; }

    public ICommand WholeYearCommand { get; }

    /// <summary>Shows the typed dates in the reports, or says why they cannot be shown.</summary>
    private void Show()
    {
        if (!DateText.TryParse(From, out var start) || !DateText.TryParse(To, out var end))
        {
            Error = Strings.DateFormatError;
            return;
        }

        if (ReportPeriod.Check(Year, start, end) is { } error)
        {
            Error = Texts.ReportPeriodError(error, Year);
            return;
        }

        Use(new ReportPeriod(Year, start, end));
    }

    /// <summary>Shows a period in the reports, and its dates in the fields as the program writes dates.</summary>
    [MemberNotNull(nameof(Period), nameof(From), nameof(To))]
    private void Use(ReportPeriod period)
    {
        Error = null;
        From = DateText.Format(period.Start);
        To = DateText.Format(period.End);
        Period = period;
        OnPropertyChanged(nameof(Shown));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
