namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// What is missing in a period: the documents that stayed out of the file of
/// the 606, with the reason of each one.
/// A purchase left out of the file is a purchase the Office Virtual would
/// reject, and only the accountant can fix it.
/// </summary>
public record DgiiPeriodMissingDto(
    // The purchases of the period that the file cannot carry.
    IReadOnlyList<DgiiExcludedPurchaseDto> Purchases,
    // The electronic invoices the taxpayer received that the file cannot
    // carry.
    IReadOnlyList<DgiiExcludedElectronicDocumentDto> ElectronicDocuments);
