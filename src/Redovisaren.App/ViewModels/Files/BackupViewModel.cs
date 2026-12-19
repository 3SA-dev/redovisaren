using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The backups of the open bookkeeping file: the Backup page, the notice at the top of the window when the books are
/// in no copy, and the copy that is made when the file is closed. The folder is only read or written while the
/// window says so, since it can be on a disk that has to wake up or on another computer that does not answer.
/// </summary>
public sealed class BackupViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private readonly RememberedPath _rememberedFolder;
    private readonly IFileDialogs _dialogs;
    private readonly BusyWork _busy;

    /// <param name="folder">Where the computer remembers the backup folder.</param>
    /// <param name="busy">Shows that the program is busy while the folder is read or a copy is made.</param>
    public BackupViewModel(BookkeepingFile file, RememberedPath folder, IFileDialogs dialogs, BusyWork busy)
    {
        _file = file;
        _rememberedFolder = folder;
        _dialogs = dialogs;
        _busy = busy;
        Folder = folder.Load() is { } path ? new BackupFolder(path) : null;
        Notice = NoticeNow();
        ChooseFolderCommand = new RelayCommand(ChooseFolder);
        SaveCommand = new RelayCommand(BackUpNow);
    }

    public string Intro { get; } = Texts.Format(Strings.BackupIntro, BackupFolder.CopiesKept);

    /// <summary>The folder for the copies, or a sentence that says that none is chosen.</summary>
    public string FolderText => Folder?.Path ?? Strings.NoBackupFolder;

    /// <summary>The folder for the copies, or null until the user chooses one.</summary>
    private BackupFolder? Folder
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(FolderText));
            }
        }
    }

    /// <summary>
    /// When the copies of the file in the folder were made, newest first, as in "18.12.2026 kl. 16.45". Null while no
    /// folder is chosen or the folder cannot be read, and then the page shows no copies at all.
    /// </summary>
    public IReadOnlyList<string>? Copies
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ListsCopies));
                OnPropertyChanged(nameof(CopiesNote));
            }
        }
    }

    /// <summary>Whether the page lists the copies, which it does once the folder has been read.</summary>
    public bool ListsCopies => Copies is not null;

    /// <summary>The sentence under the copies: that there are none yet, or how one is restored.</summary>
    public string? CopiesNote => Copies switch
    {
        null => null,
        [] => Strings.NoBackupCopies,
        _ => Strings.BackupRestoreHint,
    };

    /// <summary>
    /// What the top of the window says about the backups, or null when the newest copy holds the books. It is worked
    /// out when the file is opened, when a folder is chosen and after each backup, but not after each change, since a
    /// copy is made when the file is closed.
    /// </summary>
    public string? Notice
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasNotice));
            }
        }
    }

    public bool HasNotice => Notice is not null;

    /// <summary>What the last backup did, on the Backup page.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Why the last backup was not made, or why the copies cannot be listed, on the Backup page.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand ChooseFolderCommand { get; }

    /// <summary>
    /// Saves a copy of the file in the folder now, unless the newest copy holds the books. Without a folder it asks for
    /// one first. It is the button of the page's save bar and of the notice at the top.
    /// </summary>
    public ICommand SaveCommand { get; }

    /// <summary>Reads the copies in the folder again, for when the page is shown.</summary>
    public void Refresh()
    {
        Status = null;
        Problem = ListCopies();
    }

    /// <summary>
    /// Copies the file before it is closed, if a folder is chosen and the books changed since the newest copy. Without a
    /// folder nothing is copied, as the notice at the top has said.
    /// </summary>
    /// <returns>Why no copy could be made, or null.</returns>
    public string? BackUpBeforeClosing()
    {
        if (Folder is not { } folder)
        {
            return null;
        }

        try
        {
            _busy.Run(Strings.BackingUp, () => folder.Add(_file, DateTime.Now));
            return null;
        }
        catch (BackupException e)
        {
            return Texts.Format(Strings.BackupFailedOnClose, Texts.BackupError(e, folder.Path));
        }
    }

    private void ChooseFolder()
    {
        if (AskForFolder() is not null)
        {
            Refresh();
            Notice = NoticeNow();
        }
    }

    private void BackUpNow()
    {
        if ((Folder ?? AskForFolder()) is not { } folder)
        {
            return;
        }

        try
        {
            var (made, copies) = _busy.Run(Strings.BackingUp, () => (folder.Add(_file, DateTime.Now), folder.CopiesOf(_file)));
            Status = made ? Texts.SavedNow(Strings.BackupDone) : Strings.BackupUnchanged;
            Problem = null;
            Copies = Times(copies);
            Notice = null;
        }
        catch (BackupException e)
        {
            // The copies that were listed are still there, since a backup that fails removes none.
            Status = null;
            Problem = Notice = Texts.BackupError(e, folder.Path);
        }
    }

    /// <summary>Asks for the folder for the copies and remembers it on this computer.</summary>
    /// <returns>The folder, or null when the user cancels.</returns>
    private BackupFolder? AskForFolder()
    {
        if (_dialogs.ChooseBackupFolder(Folder?.Path) is not { } path)
        {
            return null;
        }

        _rememberedFolder.Save(path);
        Folder = new BackupFolder(path);
        return Folder;
    }

    /// <summary>Lists the copies of the file in the folder.</summary>
    /// <returns>Why they cannot be listed, or null.</returns>
    private string? ListCopies()
    {
        Copies = null;
        if (Folder is not { } folder)
        {
            return null;
        }

        try
        {
            Copies = Times(_busy.Run(Strings.ReadingBackupFolder, () => folder.CopiesOf(_file)));
            return null;
        }
        catch (BackupException e)
        {
            return Texts.BackupError(e, folder.Path);
        }
    }

    /// <summary>When each copy was made, as the page lists it.</summary>
    private static List<string> Times(IEnumerable<BackupCopy> copies) => [.. copies.Select(copy => Texts.DateAndTime(copy.TakenAt))];

    /// <summary>What the top of the window says about the backups now, or null when the newest copy holds the books.</summary>
    private string? NoticeNow()
    {
        if (Folder is not { } folder)
        {
            return Strings.BackupNoticeNoFolder;
        }

        try
        {
            return _busy.Run(Strings.ReadingBackupFolder, () => folder.HasCopyOf(_file)) ? null : Strings.BackupNoticeNotCopied;
        }
        catch (BackupException e)
        {
            return Texts.BackupError(e, folder.Path);
        }
    }
}
