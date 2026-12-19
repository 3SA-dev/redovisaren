using System.Windows.Input;
using System.Windows.Threading;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// Slow work, such as a backup to a USB stick, that runs on another thread while the window says what the program is
/// doing. The window takes no input meanwhile, so nothing else uses the bookkeeping file at the same time.
/// </summary>
public sealed class BusyWork : ObservableObject
{
    /// <summary>What the program is doing, such as "Tar backup…", or null when it is not busy.</summary>
    public string? Text
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(IsIdle));
            }
        }
    }

    public bool IsBusy => Text is not null;

    public bool IsIdle => Text is null;

    /// <summary>
    /// Runs the work on another thread and returns its result, or throws its exception, once it is done. Until then
    /// the window keeps drawing itself and shows <paramref name="text"/>, instead of seeming to hang.
    /// </summary>
    public T Run<T>(string text, Func<T> work)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var focused = Keyboard.FocusedElement;
        Text = text;
        try
        {
            var task = Task.Run(work);

            // The window's own loop runs inside this one until the work is done, as it does while a dialog is open.
            // The work's thread ends the loop through the window's thread, which wakes the loop up.
            var frame = new DispatcherFrame();
            task.ContinueWith(_ => dispatcher.InvokeAsync(() => frame.Continue = false), TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
            return task.GetAwaiter().GetResult();
        }
        finally
        {
            // The window took no input while it was busy, and that took the keyboard focus away, so it goes back.
            Text = null;
            focused?.Focus();
        }
    }
}
