using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>The start page, shown while no bookkeeping file is open.</summary>
/// <param name="problem">Why the file the user wanted could not be opened, or null.</param>
public sealed class StartViewModel(MainViewModel main, string? problem) : ObservableObject
{
    public string? Problem { get; } = problem;

    public ICommand NewFileCommand { get; } = new RelayCommand(main.StartNewFile);

    public ICommand OpenFileCommand { get; } = new RelayCommand(main.ChooseFileToOpen);
}
