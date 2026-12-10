using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A part of the books that the user chooses on the left, such as the chart of accounts.</summary>
/// <param name="open">Makes the part's page, read from the file as it is now.</param>
public sealed class BooksSection(string name, Func<ObservableObject> open) : ObservableObject
{
    public string Name { get; } = name;

    public ObservableObject Open() => open();
}

/// <summary>The books in the open file: the parts to choose from on the left, and the chosen part.</summary>
public sealed class BooksViewModel : ObservableObject
{
    private readonly BookkeepingFile _file;
    private BooksSection _selectedSection;
    private ObservableObject _section;

    public BooksViewModel(MainViewModel main, BookkeepingFile file)
    {
        _file = file;
        Sections =
        [
            new BooksSection(Strings.ChartSection, () => new ChartViewModel(file)),
            new BooksSection(Strings.SettingsSection, () => new SettingsViewModel(file, saved: () => OnPropertyChanged(nameof(CompanyName)))),
        ];
        _selectedSection = Sections[0];
        _section = _selectedSection.Open();
        CloseCommand = new RelayCommand(main.CloseFile);
    }

    public string CompanyName => _file.Settings().CompanyName;

    /// <summary>The fiscal year and where the file is.</summary>
    public string Details => Texts.Format(Strings.FileDetails, Texts.Periods(_file.FiscalYears()), _file.Path);

    public IReadOnlyList<BooksSection> Sections { get; }

    /// <summary>The chosen part. Its page is read from the file again each time it is chosen.</summary>
    public BooksSection SelectedSection
    {
        get => _selectedSection;
        set
        {
            // The list can lose its selection, for example with Ctrl and a click; the page stays then.
            if (value is not null && SetProperty(ref _selectedSection, value))
            {
                Section = value.Open();
            }
        }
    }

    /// <summary>The page of the chosen part: a <see cref="ChartViewModel"/> or a <see cref="SettingsViewModel"/>.</summary>
    public ObservableObject Section
    {
        get => _section;
        private set => SetProperty(ref _section, value);
    }

    public ICommand CloseCommand { get; }
}
