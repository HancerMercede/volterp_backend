namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// An electronic invoice the taxpayer received that stayed out of the file of
/// the 606, and why.
/// The document itself is not something the accountant fixes in the ERP, but
/// it has to know that it is not in the file: the Office Virtual refuses the
/// form while it is missing.
/// </summary>
public record DgiiExcludedElectronicDocumentDto(
    // The fiscal document number (the e-NCF).
    string DocumentNumber,
    // The tax id of the issuer: the supplier of the purchase.
    string IssuerTaxId,
    // The day the taxpayer received the document: the period it is reported
    // in.
    DateOnly ReceivedDate,
    // Why it stayed out: a code of DgiiExclusionReason.
    string Reason,
    // The message that travels with the reading model.
    string Detail);
