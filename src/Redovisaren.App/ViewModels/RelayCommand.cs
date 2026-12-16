using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>What a button or a key does: runs an action, whenever <paramref name="canExecute"/> allows it.</summary>
public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    /// <summary>WPF asks again whether the command can run after each click or key press.</summary>
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute();
}
