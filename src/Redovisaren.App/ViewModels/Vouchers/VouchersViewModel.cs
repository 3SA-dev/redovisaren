using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Core.Accounting;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>A voucher in the list, with its date and amount as the program shows them. The amount has no euro sign, as in the reports.</summary>
public sealed class VoucherRow(Voucher voucher)
{
    public Voucher Voucher { get; } = voucher;

    public int Number => Voucher.Number;

    public string Date => DateText.Format(Voucher.Date);

    public string Description => Voucher.Description;

    public string Amount => Voucher.Total.ToString();
}

/// <summary>
/// The vouchers (verifikat) of the fiscal year: the list in number order, and next to it a panel with the form for
/// a new voucher, the voucher chosen in the list, or the form that corrects it.
/// </summary>
public sealed class VouchersViewModel : ObservableObject, IListWithPanel, IFormPage
{
    private readonly VoucherBooks _books;
    private readonly VoucherForm _form;
    private IReadOnlyLedger _ledger;
    private IReadOnlyList<VoucherRow> _rows = [];
    private VoucherRow? _selected;
    private object _panel;

    public VouchersViewModel(BookkeepingFile file, IFileDialogs dialogs)
    {
        _books = new VoucherBooks(file, dialogs);
        _form = new VoucherForm(_books, AddBooked);
        _panel = _form;
        Reload();
        NewCommand = new RelayCommand(ShowForm);
    }

    /// <inheritdoc/>
    public event EventHandler? PanelShown;

    /// <inheritdoc/>
    public event EventHandler<object>? RowAdded;

    public IReadOnlyList<VoucherRow> Rows
    {
        get => _rows;
        private set => SetProperty(ref _rows, value);
    }

    /// <summary>The voucher chosen in the list, or null while none is.</summary>
    public VoucherRow? Selected
    {
        get => _selected;
        set
        {
            // The list loses its choice when it is read again, or with Ctrl and a click; the panel stays then.
            if (SetProperty(ref _selected, value) && value is not null)
            {
                Panel = DetailsOf(value.Voucher, status: null);
            }
        }
    }

    /// <summary>
    /// What the panel next to the list shows: the <see cref="VoucherForm"/> for a new voucher, the
    /// <see cref="VoucherDetails"/> of the chosen voucher, or a <see cref="CorrectionForm"/>.
    /// </summary>
    public object Panel
    {
        get => _panel;
        private set => SetProperty(ref _panel, value);
    }

    public ICommand NewCommand { get; }

    /// <summary>
    /// Whether the form for a new voucher has something in it, also while the panel shows a booked voucher, or a
    /// correction in the panel is changed.
    /// </summary>
    public bool HasUnsavedChanges => _form.HasUnsavedChanges || Panel is CorrectionForm { HasUnsavedChanges: true };

    public string? WhatStays => _form.WhatStays;

    /// <summary>Chooses a voucher in the list, which shows it in the panel, as when a report opens it.</summary>
    public void Show(int number) => Selected = Rows.FirstOrDefault(row => row.Number == number);

    /// <summary>Shows the form for a new voucher with a document attached, such as one from the inbox.</summary>
    public void NewWith(DocumentInfo document)
    {
        ShowForm();
        _form.Documents.AttachStored(document);
    }

    /// <summary>
    /// Attaches files that the owner drops on the page to the form for a new voucher, if the panel shows it. Returns
    /// whether it did. A booked voucher takes no dropped files, since a document attached to it can never be taken
    /// away again.
    /// </summary>
    public bool TryAttachDropped(IReadOnlyList<string> paths)
    {
        if (Panel is not VoucherForm form)
        {
            return false;
        }

        form.Documents.AttachFiles(paths);
        return true;
    }

    /// <summary>Reads the vouchers from the file again, after one is booked.</summary>
    [MemberNotNull(nameof(_ledger))]
    private void Reload()
    {
        _ledger = _books.Ledger();
        Rows = [.. _ledger.Vouchers.Select(voucher => new VoucherRow(voucher))];
    }

    /// <summary>Shows the form for a new voucher. What was typed in it before is still there.</summary>
    private void ShowForm()
    {
        Selected = null;
        ShowInPanel(_form);
    }

    /// <summary>Shows something in the panel that the owner did not choose in the list, and lets the page move the cursor there.</summary>
    private void ShowInPanel(object panel)
    {
        Panel = panel;
        PanelShown?.Invoke(this, EventArgs.Empty);
    }

    private VoucherDetails DetailsOf(Voucher voucher, string? status) =>
        new(_books, voucher, _ledger.CorrectionOf(voucher.Number), status, ShowCorrection);

    private void ShowCorrection(Voucher original) =>
        ShowInPanel(new CorrectionForm(_books, original, AddCorrection, cancel: () => ShowInPanel(DetailsOf(original, status: null))));

    /// <summary>Shows a voucher that the form booked in the list, and keeps the form for the next voucher.</summary>
    private void AddBooked(Voucher voucher)
    {
        Reload();
        RowAdded?.Invoke(this, RowOf(voucher));
        ShowInPanel(_form);
    }

    /// <summary>Chooses a booked correction in the list, and shows it with a sentence that says it was booked.</summary>
    private void AddCorrection(Voucher correction)
    {
        Reload();
        var row = RowOf(correction);

        // The choice is set past the setter, which would first show the correction without the sentence.
        SetProperty(ref _selected, row, nameof(Selected));
        ShowInPanel(DetailsOf(row.Voucher, Texts.SavedNow(Strings.CorrectionBooked, row.Number)));
    }

    private VoucherRow RowOf(Voucher voucher) => Rows.Single(row => row.Number == voucher.Number);
}
