using Redovisaren.Core.Accounting;

namespace Redovisaren.Storage;

/// <summary>What a bookkeeping file holds, in short: enough to recognise a copy before it is restored.</summary>
/// <param name="CompanyName">The company's name.</param>
/// <param name="FiscalYears">The fiscal years, oldest first.</param>
/// <param name="VoucherCount">The vouchers in all fiscal years.</param>
/// <param name="LatestVoucherDate">The date of the latest voucher, or null when there is none.</param>
/// <param name="DocumentCount">The documents in the file, also those that wait in the inbox.</param>
/// <param name="Revision">
/// The file's revision (<see cref="BookkeepingFile.Revision"/>), or null in a copy of a file made before files had revisions.
/// </param>
public sealed record FileSummary(
    string CompanyName,
    IReadOnlyList<FiscalYear> FiscalYears,
    int VoucherCount,
    DateOnly? LatestVoucherDate,
    int DocumentCount,
    string? Revision);
