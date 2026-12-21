using System.IO;
using System.Windows.Input;
using Redovisaren.App.Resources;
using Redovisaren.Core;
using Redovisaren.Storage;

namespace Redovisaren.App.ViewModels;

/// <summary>
/// A made invoice, chosen in the list: its dates, its customer and its total, the voucher of its sale, and buttons that
/// show its PDF and save a copy of it, such as to send to the customer.
/// </summary>
public sealed class InvoiceDetails : ObservableObject
{
    private readonly VoucherBooks _books;
    private readonly DocumentInfo _document;

    /// <param name="books">Where the invoice is booked.</param>
    /// <param name="invoice">The invoice.</param>
    /// <param name="status">What was just done, such as making this invoice, or null.</param>
    public InvoiceDetails(VoucherBooks books, InvoiceInfo invoice, string? status)
    {
        _books = books;

        // The PDF is the underlag of the invoice's voucher, and a document that belongs to a voucher is never removed.
        _document = books.File.FindDocument(invoice.DocumentId)
            ?? throw new InvalidOperationException($"Invoice {invoice.Number} has no PDF.");
        Heading = Texts.Format(Strings.InvoiceHeading, invoice.Number);
        InvoiceDate = DateText.Format(invoice.InvoiceDate);
        DeliveryDate = DateText.Format(invoice.DeliveryDate);
        DueDate = DateText.Format(invoice.DueDate);
        Customer = $"{invoice.CustomerName}\n{invoice.CustomerAddress}";
        Total = Texts.Euros(invoice.Total);
        VoucherNote = Texts.Format(Strings.InvoiceVoucherNote, invoice.Voucher.Number);
        Status = status;
        ShowCommand = new RelayCommand(Show);
        SaveCopyCommand = new RelayCommand(SaveCopy);
    }

    public string Heading { get; }

    public string InvoiceDate { get; }

    public string DeliveryDate { get; }

    public string DueDate { get; }

    /// <summary>The customer's name and address, one line per row.</summary>
    public string Customer { get; }

    public string Total { get; }

    /// <summary>Which voucher booked the sale.</summary>
    public string VoucherNote { get; }

    /// <summary>What was just done, such as making the invoice or saving a copy of it.</summary>
    public string? Status
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Why the PDF could not be shown, or why the copy could not be saved.</summary>
    public string? Problem
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ICommand ShowCommand { get; }

    public ICommand SaveCopyCommand { get; }

    private void Show()
    {
        Status = null;
        Problem = DocumentViewer.Open(_books.File, _document);
    }

    /// <summary>Saves a copy of the PDF where the owner chooses, such as to attach it to an e-mail.</summary>
    private void SaveCopy()
    {
        if (_books.Dialogs.ChooseInvoiceCopy(_document.FileName) is not { } path)
        {
            return;
        }

        Status = Problem = null;
        try
        {
            File.WriteAllBytes(path, _books.File.ReadDocument(_document.Id));
            Status = Texts.SavedNow(Strings.InvoiceCopySaved, path);
        }
        catch (Exception e) when (Files.IsAccessError(e))
        {
            Problem = Strings.InvoiceCopyNotSaved;
        }
    }
}
