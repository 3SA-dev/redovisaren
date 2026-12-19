namespace Redovisaren.App.ViewModels;

/// <summary>
/// A page of the books with a form, such as the vouchers or the settings. What the owner has changed on it is lost when
/// the page goes away before it is saved, so the books ask first (see <see cref="BooksViewModel.MayLeave"/>).
/// </summary>
public interface IFormPage
{
    /// <summary>Whether something is typed, chosen or attached on the page that is not saved.</summary>
    bool HasUnsavedChanges { get; }

    /// <summary>
    /// What stays although the changes are lost, such as the documents attached to a voucher that is not booked, or
    /// null.
    /// </summary>
    string? WhatStays => null;
}
