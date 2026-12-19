using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// What the program's window shows: the start page while no bookkeeping file is open, the form for
/// a new file, a copy to restore, or the books in the open file. One file is open at a time.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IFileDialogs _dialogs;
    private readonly IUnsavedChangesQuestion _question;
    private readonly RememberedPaths _remembered;
    private BookkeepingFile? _file;
    private BackupViewModel? _backup;
    private ObservableObject _page;

    /// <param name="question">Asks before a page with changes that are not saved goes away.</param>
    public MainViewModel(IFileDialogs dialogs, IUnsavedChangesQuestion question, RememberedPaths remembered)
    {
        _dialogs = dialogs;
        _question = question;
        _remembered = remembered;
        _page = new StartViewModel(this, problem: null);
    }

    /// <summary>
    /// The page in the window: a <see cref="StartViewModel"/>, a <see cref="NewFileViewModel"/>, a
    /// <see cref="RestoreViewModel"/> or a <see cref="BooksViewModel"/>. App.xaml says how each one looks.
    /// </summary>
    public ObservableObject Page
    {
        get => _page;
        private set => SetProperty(ref _page, value);
    }

    /// <summary>Slow work, such as a backup, during which the window says what the program does and takes no input.</summary>
    public BusyWork Busy { get; } = new();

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

    /// <summary>Asks which backup copy to restore, and shows what the copy holds, or on the start page why it cannot be read.</summary>
    public void ChooseCopyToRestore()
    {
        if (_dialogs.ChooseBackupCopy(_remembered.BackupFolder.Load()) is not { } path)
        {
            return;
        }

        try
        {
            var summary = Busy.Run(Strings.ReadingCopy, () => BookkeepingFile.ReadCopy(path));
            Page = new RestoreViewModel(this, path, summary);
        }
        catch (BookkeepingFileException e)
        {
            Page = new StartViewModel(this, Texts.Format(Strings.CannotReadCopy, path, Texts.FileError(e)));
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
    private void Show(BookkeepingFile file)
    {
        CloseWithoutBackup();
        _file = file;
        _remembered.RecentFile.Save(file.Path);
        _backup = new BackupViewModel(file, _remembered.BackupFolder, _dialogs, Busy);
        Page = new BooksViewModel(this, file, _dialogs, _backup, _question);
    }

    /// <summary>
    /// Copies the open file to the backup folder, closes it and goes back to the start page, which says if no copy
    /// could be made. The file stays open if the owner chooses to keep changes on the page that are not saved.
    /// </summary>
    public void CloseFile()
    {
        if (!MayClose(Leaving.File))
        {
            return;
        }

        string? problem = null;
        try
        {
            problem = BackUpBeforeClosing();
        }
        finally
        {
            // The file is closed also after an error that the backup does not expect, as when the window is closed, and
            // the program then says what went wrong, as after any other unexpected error.
            CloseWithoutBackup();
            Page = new StartViewModel(this, problem);
        }
    }

    /// <summary>
    /// Copies the open file to the backup folder before the file or the program is closed, if a folder is chosen and
    /// the books changed since the newest copy.
    /// </summary>
    /// <returns>Why no copy could be made, or null.</returns>
    public string? BackUpBeforeClosing() => _backup?.BackUpBeforeClosing();

    /// <summary>
    /// Whether the open file or the program may close. If the page in the books has changes that are not saved, the
    /// owner is asked first (see <see cref="BooksViewModel.MayLeave"/>).
    /// </summary>
    /// <param name="leaving">What closes: the file or the program.</param>
    public bool MayClose(Leaving leaving) => Page is not BooksViewModel books || books.MayLeave(leaving);

    public void Dispose() => CloseWithoutBackup();

    /// <summary>Closes the open file without copying it, so that nothing uses the file any more.</summary>
    private void CloseWithoutBackup()
    {
        _file?.Dispose();
        _file = null;
        _backup = null;
    }
}
