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
    /// if no copy could be made. While the program is busy, for example with a backup, the window does not close.
    /// </summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_backedUp || DataContext is not MainViewModel main)
        {
            return;
        }

        // The window stays open during the backup, since it says "Tar backup…" meanwhile. The backup cannot run while
        // the window is closing, so this close is cancelled and the window is closed again after the backup.
        e.Cancel = true;
        if (_backingUp || main.Busy.IsBusy)
        {
            return;
        }

        _backingUp = true;
        Dispatcher.InvokeAsync(() => BackUpAndClose(main));
    }

    private void BackUpAndClose(MainViewModel main)
    {
        if (main.BackUpBeforeClosing() is { } problem)
        {
            MessageBox.Show(this, problem, Strings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        _backedUp = true;
        Close();
    }
}
