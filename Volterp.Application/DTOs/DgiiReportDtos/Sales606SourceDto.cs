using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The fiscal facts of one purchase of a month, as the query reads them: the
/// facts of the document (the supplier, the NCF, the dates, the form of
/// payment) and the lines, which are what split the amount between the goods
/// and the services and what carries the rate of the ITBIS.
/// The row of the report is built from these, not the other way around.
/// </summary>
public record Sales606SourceDto(
    string? SupplierIdentification,
    PurchaseKind PurchaseKind,
    string? DocumentNumber,
    string? ModifiedDocumentNumber,
    DateOnly DocumentDate,
    DateOnly? PaymentDate,
    PurchasePaymentMethod PaymentMethod,
    IReadOnlyList<Sales606ItemSourceDto> Items);
