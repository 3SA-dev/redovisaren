using System.Windows.Input;

namespace Redovisaren.App.ViewModels;

/// <summary>The start page, shown while no bookkeeping file is open.</summary>
/// <param name="problem">
/// What went wrong with what the user did last, or null: a file that could not be opened, a copy that cannot be
/// restored, or a backup that could not be made when the file was closed.
/// </param>
public sealed class StartViewModel(MainViewModel main, string? problem) : ObservableObject
{
    public string? Problem { get; } = problem;

    public ICommand NewFileCommand { get; } = new RelayCommand(main.StartNewFile);

    public ICommand OpenFileCommand { get; } = new RelayCommand(main.ChooseFileToOpen);

    public ICommand RestoreCommand { get; } = new RelayCommand(main.ChooseCopyToRestore);
}
