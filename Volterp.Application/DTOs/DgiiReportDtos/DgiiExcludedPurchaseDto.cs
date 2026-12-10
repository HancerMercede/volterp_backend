namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// A purchase that stayed out of the file of the 606, and why.
/// The accountant is the one who can fix it: the file is refused by the
/// Office Virtual while the purchase is missing its fiscal document or the
/// identification of its supplier.
/// </summary>
public record DgiiExcludedPurchaseDto(
    // The code of the purchase in the ERP: the accountant opens it with it.
    string Code,
    // The fiscal document of the purchase, when it has one.
    string? DocumentNumber,
    // The name of the supplier.
    string SupplierName,
    // The identification of the supplier, when it has one.
    string? SupplierIdentification,
    // Why it stayed out: a code of DgiiExclusionReason.
    string Reason);
