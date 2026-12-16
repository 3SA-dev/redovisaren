using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// Base for the view models, the classes behind the windows. It tells the window when a property
/// changes, so that the window shows the new value.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets a property's field and tells the window, if the value changed.</summary>
    /// <returns>Whether the value changed.</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Tells the window that a property has a new value.</summary>
    protected void OnPropertyChanged([CallerMemberName] string propertyName = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
