using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core.Entries;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// The templates on the Kvitto tab, for receipts that come back, such as the office rent. Fyll i fills in the receipt
/// from the chosen template, and Spara som mall saves the receipt as one, with what it is about as the template's name.
/// The date and the documents are each receipt's own, so the owner adds them every time.
/// </summary>
public sealed class ReceiptTemplates : ObservableObject
{
    private readonly VoucherBooks _books;
    private readonly DateAndDescription _header;
    private readonly ReceiptFields _receipt;

    /// <param name="books">Where the templates are kept.</param>
    /// <param name="header">The voucher's description, which is a template's name.</param>
    /// <param name="receipt">The receipt that a template fills in, or is made from.</param>
    public ReceiptTemplates(VoucherBooks books, DateAndDescription header, ReceiptFields receipt)
    {
        _books = books;
        _header = header;
        _receipt = receipt;
        Templates = books.Templates();
        FillCommand = new RelayCommand(Fill, () => Chosen is not null);
        SaveCommand = new RelayCommand(Save);
    }

    public IReadOnlyList<EntryTemplate> Templates
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasTemplates));
                OnPropertyChanged(nameof(ChoiceHint));
            }
        }
    }

    public bool HasTemplates => Templates.Count > 0;

    /// <summary>How a template is used, or, before there are any, how one is made.</summary>
    public string ChoiceHint => HasTemplates ? Strings.TemplateHint : Strings.NoTemplatesHint;

    /// <summary>
    /// The template that Fyll i fills in the receipt from. Choosing one changes nothing yet, so that going through the
    /// list with the arrow keys never changes the receipt on the way.
    /// </summary>
    public EntryTemplate? Chosen
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Whether Spara som mall saves the amount too, for a receipt whose amount is the same every time.</summary>
    public bool SaveAmount
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>What the last save did.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Says next to the button that the template was not saved, and why.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand FillCommand { get; }

    public ICommand SaveCommand { get; }

    /// <summary>
    /// Forgets what the last save said, for the next voucher. The chosen template stays, so that the next receipt of
    /// the same kind, such as the next month's rent, is filled in with one press.
    /// </summary>
    public void ClearStatus()
    {
        Status = Problem = null;
    }

    private void Fill()
    {
        if (Chosen is not { } template)
        {
            return;
        }

        ClearStatus();
        _header.FillDescription(template.Name);
        _receipt.Fill(template);
    }

    /// <summary>
    /// Saves the receipt as a template, in place of a template with the same name. The rest of the settings are read
    /// from the file again, so that they are saved as they are.
    /// </summary>
    private void Save()
    {
        ClearStatus();
        var hasName = _header.RequireDescription(Strings.TemplateNeedsDescription);
        var template = _receipt.TryBuildTemplate(_header.TrimmedDescription, SaveAmount);
        if (!hasName || template is null)
        {
            Problem = Strings.TemplateNotSaved;
            return;
        }

        var settings = _books.File.Settings();
        var saved = settings.WithTemplate(template);
        var errors = _books.File.UpdateSettings(saved);
        if (errors.Count > 0)
        {
            Problem = Texts.SettingsError(errors[0]);
            return;
        }

        // A template with the name of another takes its place, so there are as many templates as before.
        var changedOne = saved.Templates.Count == settings.Templates.Count;
        Templates = _books.Templates();
        Status = Texts.SavedNow(changedOne ? Strings.TemplateChanged : Strings.TemplateSaved, template.Name);
    }
}
