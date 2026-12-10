using Volterp.ElectronicInvoicing.Xml;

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
    // document is not filed.
    DateOnly? DocumentDate,
    // The lines of the signed document, which split the amount between the
    // goods and the services and carry the rate of the ITBIS.
    IReadOnlyList<Sales606ItemSourceDto> Items,
    // The signed document can say that its amounts already include the ITBIS
    // (the "IndicadorMontoGravado"). The format asks for the amount without
    // taxes, so the base of the line is the amount divided by one plus the
    // rate.
    bool AmountsIncludeItbis,
    // How the document was paid, in the vocabulary of the signed document
    // (its "TipoPago"). It is the same fact the twenty-third casilla of the
    // 606 asks, in the vocabulary of the format.
    EcfPaymentType? PaymentType,
    // The document a credit or debit note modifies (its "NCFModificado"):
    // the fifth casilla of the 606 when there is no purchase of the ERP.
    string? ModifiedDocumentNumber,
    // The day the taxpayer received the document.
    DateOnly ReceivedAt,
    // Why the document is not filed. Null when it is.
    string? ExcludedReason);
