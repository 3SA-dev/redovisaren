using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The backups of the open bookkeeping file: the Backup page, the notice at the top of the window when the books are
/// in no copy, and the copy that is made when the file is closed.
/// </summary>
public sealed class BackupViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private readonly RememberedPath _rememberedFolder;
    private readonly IFileDialogs _dialogs;
    private readonly BusyWork _busy;

    /// <param name="folder">Where the computer remembers the backup folder.</param>
    /// <param name="busy">Shows that the program is busy while a copy is made.</param>
    public BackupViewModel(BookkeepingFile file, RememberedPath folder, IFileDialogs dialogs, BusyWork busy)
    {
        _file = file;
        _rememberedFolder = folder;
        _dialogs = dialogs;
        _busy = busy;
        Folder = folder.Load();
        Notice = NoticeNow();
        ChooseFolderCommand = new RelayCommand(() => ChooseFolder());
        SaveCommand = new RelayCommand(BackUpNow);
    }

    public string Intro { get; } = Texts.Format(Strings.BackupIntro, BackupFolder.CopiesKept);

    /// <summary>The folder for the copies, or null until the user chooses one.</summary>
    public string? Folder
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(FolderText));
            }
        }
    }

    /// <summary>The folder, or a sentence that says that none is chosen.</summary>
    public string FolderText => Folder ?? Strings.NoBackupFolder;

    /// <summary>When the copies of the file in the folder were made, newest first, as in "18.12.2026 kl. 16.45".</summary>
    public IReadOnlyList<string> Copies
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>
    /// A sentence under the copies: that there are none yet, or how one is restored. It is null while no folder is
    /// chosen or the folder cannot be read, and then the page shows no copies at all.
    /// </summary>
    public string? CopiesNote
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>
    /// What the top of the window says about the backups, or null when the newest copy holds the books. It is worked
    /// out when the file is opened, when a folder is chosen and after each backup, but not after each change, since a
    /// copy is made when the file is closed.
    /// </summary>
    public string? Notice
    {
        get;
        private set => SetProperty(ref field, value);
    }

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
            CopyIfChanged(folder);
            return null;
        }
        catch (BackupException e)
        {
            return Texts.Format(Strings.BackupFailedOnClose, Texts.BackupError(e, folder));
        }
    }

    /// <summary>Asks for the folder for the copies and remembers it on this computer.</summary>
    /// <returns>The folder, or null when the user cancels.</returns>
    private string? ChooseFolder()
    {
        if (_dialogs.ChooseBackupFolder(Folder) is not { } folder)
        {
            return null;
        }

        _rememberedFolder.Save(folder);
        Folder = folder;
        Status = null;
        Problem = ListCopies();
        Notice = NoticeNow();
        return folder;
    }

    private void BackUpNow()
    {
        if ((Folder ?? ChooseFolder()) is not { } folder)
        {
            return;
        }

        try
        {
            Status = CopyIfChanged(folder) ? Texts.SavedNow(Strings.BackupDone) : Strings.BackupUnchanged;
            Problem = ListCopies();
            Notice = null;
        }
        catch (BackupException e)
        {
            Status = null;
            Problem = Notice = Texts.BackupError(e, folder);
            ListCopies();
        }
    }

    /// <summary>
    /// Copies the file into the folder, unless the newest copy holds the books, while the window says that it is
    /// taking a backup.
    /// </summary>
    /// <returns>Whether a copy was made.</returns>
    /// <exception cref="BackupException">No whole copy could be made.</exception>
    private bool CopyIfChanged(string folder) => _busy.Run(Strings.BackingUp, () =>
    {
        var backups = new BackupFolder(folder);
        if (backups.HasCopyOf(_file))
        {
            return false;
        }

        backups.Add(_file, DateTime.Now);
        return true;
    });

    /// <summary>Lists the copies of the file in the folder.</summary>
    /// <returns>Why they cannot be listed, or null.</returns>
    private string? ListCopies()
    {
        Copies = [];
        CopiesNote = null;
        if (Folder is not { } folder)
        {
            return null;
        }

        try
        {
            Copies = [.. new BackupFolder(folder).CopiesOf(_file.Path).Select(copy => Texts.DateAndTime(copy.TakenAt))];
            CopiesNote = Copies.Count > 0 ? Strings.BackupRestoreHint : Strings.NoBackupCopies;
            return null;
        }
        catch (BackupException e)
        {
            return Texts.BackupError(e, folder);
        }
    }

    /// <summary>What the top of the window says about the backups now, or null when the newest copy holds the books.</summary>
    private string? NoticeNow()
    {
        if (Folder is not { } folder)
        {
            return Strings.BackupNoticeNoFolder;
        }

        try
        {
            return new BackupFolder(folder).HasCopyOf(_file) ? null : Strings.BackupNoticeNotCopied;
        }
        catch (BackupException e)
        {
            return Texts.BackupError(e, folder);
        }
    }
}
