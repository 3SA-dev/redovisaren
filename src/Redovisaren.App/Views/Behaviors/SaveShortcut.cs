using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Redovisaren.App.Views;

/// <summary>
/// Lets Ctrl+Enter anywhere in a form run its command, such as booking a voucher. A control that takes Enter itself
/// gets the key first: in an open list, Ctrl+Enter only chooses the highlighted item, and the next Ctrl+Enter runs the
/// command. A button would take Ctrl+Enter as a press of itself, so on a button, such as "Bifoga filer…" or "Ta bort",
/// the command runs instead. The key is used up also while the command cannot run.
/// </summary>
public static class SaveShortcut
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(SaveShortcut), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(UIElement form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return (ICommand?)form.GetValue(CommandProperty);
    }

    public static void SetCommand(UIElement form, ICommand? value)
    {
        ArgumentNullException.ThrowIfNull(form);
        form.SetValue(CommandProperty, value);
    }

    private static void OnCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var form = (UIElement)element;
        form.PreviewKeyDown -= RunOnButton;
        form.KeyDown -= Run;
        if (e.NewValue is not null)
        {
            form.PreviewKeyDown += RunOnButton;
            form.KeyDown += Run;
        }
    }

    /// <summary>Runs the command on a button, before the button takes the key.</summary>
    private static void RunOnButton(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is ButtonBase)
        {
            Run(sender, e);
        }
    }

    /// <summary>Runs the command when the control with the cursor has not used the key.</summary>
    private static void Run(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            GetCommand((UIElement)sender)?.TryExecute(parameter: null);
            e.Handled = true;
        }
    }
}
