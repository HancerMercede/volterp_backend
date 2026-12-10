namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// An electronic invoice the taxpayer received that the file of the 606
/// cannot carry, as the reader brings it: the facts of the document and the
/// reason it stayed out.
/// The reason travels with the reading model (the same one the reader keeps
/// for the document that does not read), and it reaches the screen of the
/// period because the accountant has to know that the document is not in the
/// file.
/// </summary>
public record ExcludedReceivedEcf606SourceDto(
    // The tax id of the issuer: the supplier of the purchase.
    string IssuerTaxId,
    // The fiscal document number (the e-NCF).
    string DocumentNumber,
    // The day the taxpayer received the document: the period it is reported
    // in, because a document that did not read does not carry a date of
    // issue that can be trusted.
    DateOnly ReceivedDate,
    // Why the document stayed out: a code of DgiiExclusionReason.
    string Reason,
    // The message that travels with the reading model.
    string Detail,
    // The day the document was issued, when it carries one: a document that
    // reads has a date of issue that can be trusted, and it is the period
    // its file is about.
    DateOnly? DocumentDate);
