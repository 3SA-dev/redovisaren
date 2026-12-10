using System.Windows;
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

        var main = new MainViewModel(new FileDialogs(), RecentFile.ForCurrentUser());
        Exit += (_, _) => main.Dispose();

        // The window comes first, so that the program has a window even if opening the last file goes wrong.
        new MainWindow { DataContext = main }.Show();
        main.OpenRecentFile();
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
