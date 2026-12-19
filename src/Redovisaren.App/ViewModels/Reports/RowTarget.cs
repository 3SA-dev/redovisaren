namespace Redovisaren.App.ViewModels;

/// <summary>What a row of a report opens elsewhere: a voucher on the vouchers page, or an account in the huvudbok.</summary>
public abstract record RowTarget;

/// <summary>A voucher, by its number, to open on the vouchers page.</summary>
public sealed record VoucherTarget(int Number) : RowTarget;

/// <summary>An account, by its number, to show in the huvudbok.</summary>
public sealed record AccountTarget(string Number) : RowTarget;

/// <summary>A row that can open something elsewhere, such as a line of a voucher, which opens the voucher.</summary>
public interface IOpenableRow
{
    /// <summary>What the row opens, or null for a row that opens nothing, such as the sums.</summary>
    RowTarget? Target { get; }
}
