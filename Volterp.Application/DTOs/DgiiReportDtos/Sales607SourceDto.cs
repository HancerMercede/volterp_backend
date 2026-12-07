using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The fiscal facts of one document of a month, as the query reads them.
/// The row of the report is built from these, not the other way around.
/// </summary>
public record Sales607SourceDto(
    string DocumentNumber,
    string? BuyerIdentification,
    string? BuyerName,
    string? ModifiedDocumentNumber,
    DateOnly DocumentDate,
    decimal InvoicedAmount,
    decimal ItbisInvoiced,
    PaymentMethod PaymentMethod,
    IncomeType IncomeType,
    decimal TotalAmount,
    NormalFiscalDocumentType DocumentType);
