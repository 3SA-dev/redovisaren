using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Redovisaren.App.Resources;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += ShowUnexpectedError;

        var main = new MainViewModel(new FileDialogs(), new UnsavedChangesQuestion(), RememberedPaths.ForCurrentUser());
        Exit += (_, _) => main.Dispose();

        // The window comes first, so that the program has a window even if opening the last file goes wrong.
        // It starts no larger than the main screen's work area, which matters on a small screen or with high
        // display scaling: a window that is centered but taller than the screen has its title bar above the top edge.
        var window = new MainWindow { DataContext = main };
        var screen = SystemParameters.WorkArea;
        window.Width = Math.Min(window.Width, screen.Width);
        window.Height = Math.Min(window.Height, screen.Height);
        window.MinWidth = Math.Min(window.MinWidth, screen.Width);
        window.MinHeight = Math.Min(window.MinHeight, screen.Height);
        window.Show();
        main.OpenRecentFile();
    }

    /// <summary>
    /// Scrolls a list to its chosen row when the list is shown and when another row is chosen, also when the program
    /// chooses it: when a report opens a voucher in the list of vouchers, when a correction is booked, or when the
    /// owner comes back to a report. A list in a row would send its own SelectionChanged here too, so only the list's
    /// own events count.
    /// </summary>
    private void ScrollToChosenRow(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource == sender && sender is DataGrid { SelectedItem: { } row } list)
        {
            list.ScrollIntoView(row);
        }
    }

    /// <summary>
    /// Says in Swedish that something went wrong, instead of closing the program. Every change to the
    /// bookkeeping file is written whole or not at all, so the file stays as it was before the change.
    /// </summary>
    private static void ShowUnexpectedError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            Texts.Format(Strings.UnexpectedError, e.Exception.Message),
            Strings.AppTitle,
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
