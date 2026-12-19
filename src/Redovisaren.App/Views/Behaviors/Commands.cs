using System.Windows.Input;

namespace Redovisaren.App.Views;

public static class Commands
{
    /// <summary>Runs a command if it can run now, as a button does.</summary>
    public static void TryExecute(this ICommand command, object? parameter)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CanExecute(parameter))
        {
            command.Execute(parameter);
        }
    }
}
