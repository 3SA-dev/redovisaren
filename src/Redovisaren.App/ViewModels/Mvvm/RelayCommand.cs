using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>What a button or a key does: runs an action, whenever the command's condition allows it.</summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <param name="execute">What the command does.</param>
    /// <param name="canExecute">Whether the command can run now, or null when it always can.</param>
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    /// <summary>A command for what it is given, such as the chosen row of a list.</summary>
    /// <param name="execute">What the command does with what it is given.</param>
    /// <param name="canExecute">Whether the command can run now for what it is given, or null when it always can.</param>
    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>WPF asks again whether the command can run after each click or key press.</summary>
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);
}
