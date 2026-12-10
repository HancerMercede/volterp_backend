namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The reasons why a document stays out of the file of a period. They are
/// codes, not sentences: the screen of the accountant translates them, and
/// the messages of the backend are in English.
/// </summary>
public static class DgiiExclusionReason
{
    /// <summary>
    /// The purchase has no fiscal document: the line of the 606 would come
    /// with an empty column, and one inexact line rejects the whole form.
    /// </summary>
    public const string MissingFiscalDocument = "missing-fiscal-document";

    /// <summary>
    /// The supplier of the purchase has no identification: the first column
    /// of the 606 would come empty.
    /// </summary>
    public const string MissingSupplierIdentification = "missing-supplier-identification";

    /// <summary>
    /// The signed document does not read: the signature does not verify, or
    /// the document carries something the reader does not understand. The
    /// reader fails closed, so the document does not reach the file.
    /// </summary>
    public const string DocumentDoesNotRead = "document-does-not-read";

    /// <summary>
    /// The commercial approval of the document was rejected: a document the
    /// DGII rejected is not standing, so it is not a purchase to file.
    /// </summary>
    public const string CommercialApprovalRejected = "commercial-approval-rejected";

    /// <summary>
    /// The document does not say how it was paid in the vocabulary of the 606
    /// and no purchase of the ERP carries the form of payment for it: the
    /// twenty-third casilla would come empty, and one inexact line rejects
    /// the whole form.
    /// </summary>
    public const string MissingPaymentMethod = "missing-payment-method";
}
