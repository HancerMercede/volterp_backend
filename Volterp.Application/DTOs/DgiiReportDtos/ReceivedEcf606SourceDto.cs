namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// One electronic invoice the taxpayer received, as the reader brings it for
/// the format 606: the facts of the signed document (its date and its lines)
/// or the reason it could not be read.
/// The signed document is the truth about the document: its amounts, its
/// ITBIS and its date come from there. A document that does not read (its
/// signature does not verify) stays out of the file, and the reason travels
/// with it for the screen of the period.
/// </summary>
public record ReceivedEcf606SourceDto(
    // The tax id of the issuer: the supplier of the purchase.
    string IssuerTaxId,
    // The fiscal document number (the e-NCF).
    string DocumentNumber,
    // The date of the document, read from the signed document. Null when the
    // document does not read.
    DateOnly? DocumentDate,
    // The lines of the signed document, which split the amount between the
    // goods and the services and carry the rate of the ITBIS.
    IReadOnlyList<Sales606ItemSourceDto> Items,
    // Why the document could not be read. Null when it did read.
    string? UnreadableReason);
