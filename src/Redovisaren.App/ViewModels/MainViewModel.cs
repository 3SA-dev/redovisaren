using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// What the program's window shows: the start page while no bookkeeping file is open, the form for
/// a new file, or the books in the open file. One file is open at a time.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IFileDialogs _dialogs;
    private readonly RememberedPaths _remembered;
    private BookkeepingFile? _file;
    private ObservableObject _page;

    public MainViewModel(IFileDialogs dialogs, RememberedPaths remembered)
    {
        _dialogs = dialogs;
        _remembered = remembered;
        _page = new StartViewModel(this, problem: null);
    }

    /// <summary>
    /// The page in the window: a <see cref="StartViewModel"/>, a <see cref="NewFileViewModel"/> or a
    /// <see cref="BooksViewModel"/>. App.xaml says how each one looks.
    /// </summary>
    public ObservableObject Page
    {
        get => _page;
        private set => SetProperty(ref _page, value);
    }

    /// <summary>Opens the file that was open when the program was used last, if there is one.</summary>
    public void OpenRecentFile()
    {
        if (_remembered.RecentFile.Load() is { } path)
        {
            Open(path);
        }
    }

    public void ShowStart() => Page = new StartViewModel(this, problem: null);

    public void StartNewFile() => Page = new NewFileViewModel(this);

    public void ChooseFileToOpen()
    {
        if (_dialogs.ChooseFileToOpen() is { } path)
        {
            Open(path);
        }
    }

    /// <summary>Opens a file, or shows on the start page why it cannot be opened.</summary>
    private void Open(string path)
    {
        try
        {
            Show(BookkeepingFile.Open(path));
        }
        catch (BookkeepingFileException e)
        {
            Page = new StartViewModel(this, Texts.Format(Strings.CannotOpenFile, path, Texts.FileError(e)));
        }
    }

    /// <summary>
    /// Asks where a new bookkeeping file should be saved, makes it there with <paramref name="make"/> and shows its
    /// books. A folder that OneDrive syncs is refused, and so is a file that is already there.
    /// </summary>
    /// <param name="companyName">The company's name, which the file is named after at first.</param>
    /// <param name="make">Makes the file at the path that the user chose.</param>
    /// <returns>Why no file was made, or null when it was made or the user cancelled.</returns>
    public string? SaveNewFile(string companyName, Func<string, BookkeepingFile> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        if (_dialogs.ChooseNewFile(companyName) is not { } path)
        {
            return null;
        }

        if (CloudFolders.Contain(path))
        {
            return Strings.FileInCloudFolder;
        }

        try
        {
            Show(make(path));
            return null;
        }
        catch (BookkeepingFileException e)
        {
            return Texts.Format(Strings.CannotCreateFile, Texts.FileError(e));
        }
    }

    /// <summary>Shows the books in a file that was just opened or created, and remembers the file for the next start.</summary>
    public void Show(BookkeepingFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _file?.Dispose();
        _file = file;
        _remembered.RecentFile.Save(file.Path);
        Page = new BooksViewModel(this, file, _dialogs);
    }

    /// <summary>Closes the open file and goes back to the start page.</summary>
    public void CloseFile()
    {
        _file?.Dispose();
        _file = null;
        ShowStart();
    }

    public void Dispose() => _file?.Dispose();
}
