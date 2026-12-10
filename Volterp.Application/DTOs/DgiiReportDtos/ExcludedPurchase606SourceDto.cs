namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// A purchase of the period that the file of the 606 cannot carry, as the
/// reader brings it: the facts of the purchase and the reason it stayed out.
/// A purchase without a fiscal document, or whose supplier has no
/// identification, would produce a line with an empty column, and one
/// inexact line rejects the whole form. The accountant is the one who can
/// fix it, so it reaches the screen of the period.
/// </summary>
public record ExcludedPurchase606SourceDto(
    // The code of the purchase in the ERP: the accountant opens it with it.
    string Code,
    // The fiscal document of the purchase, when it has one.
    string? DocumentNumber,
    // The name of the supplier.
    string SupplierName,
    // The identification of the supplier, when it has one.
    string? SupplierIdentification,
    // Why the purchase stayed out: a code of DgiiExclusionReason.
    string Reason);
