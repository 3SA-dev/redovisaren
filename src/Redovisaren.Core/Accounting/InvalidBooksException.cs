namespace Redovisaren.Core.Accounting;

/// <summary>
/// Books booked earlier, for example read from disk, break a bookkeeping rule: numbers with gaps,
/// a voucher that does not balance, and so on. Books like that must not be used silently.
/// </summary>
public sealed class InvalidBooksException(string message) : Exception(message);
