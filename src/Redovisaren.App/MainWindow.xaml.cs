using System.ComponentModel;
using System.Windows;
using Redovisaren.App.Resources;
using Redovisaren.App.ViewModels;

namespace Redovisaren.App;

public partial class MainWindow : Window
{
    /// <summary>Whether the backup before closing has started, so that another click on the cross does nothing.</summary>
    private bool _backingUp;

    /// <summary>Whether the backup before closing is done, or could not be made, so that the window may close.</summary>
    private bool _backedUp;

    public MainWindow() => InitializeComponent();

    /// <summary>
    /// Copies the open bookkeeping file to the backup folder before the window closes, as "Stäng filen" does, and says
    /// if no copy could be made. While the program is busy, for example with a backup, the window does not close, and
    /// it stays open if the owner chooses to keep changes on the page that are not saved.
    /// </summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_backedUp || DataContext is not MainViewModel main)
        {
            return;
        }

        // The window stays open during the backup, since it says "Tar backup…" meanwhile. The backup cannot run while
        // the window is closing, so this close is cancelled and the window is closed again after the backup. BeginInvoke,
        // unlike InvokeAsync, lets an unexpected error reach the program's error message instead of keeping it unseen.
        e.Cancel = true;
        if (_backingUp || main.Busy.IsBusy || !main.MayClose(Leaving.Program))
        {
            return;
        }

        _backingUp = true;
        Dispatcher.BeginInvoke(() => BackUpAndClose(main));
    }

    private void BackUpAndClose(MainViewModel main)
    {
        try
        {
            if (main.BackUpBeforeClosing() is { } problem)
            {
                MessageBox.Show(this, problem, Strings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            // The window closes also after an error that the backup does not expect, such as a bookkeeping file that
            // cannot be read any more, and the program then says what went wrong, as after any other unexpected error.
            // Otherwise every later click on the cross would be cancelled, as if the backup were still running.
            _backedUp = true;
            Close();
        }
    }
}
