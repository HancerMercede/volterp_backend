namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The module the format asks for beside the file: the consumption invoices
/// that do not go in the detail, and the ones that are not there at all are
/// zero. The module asks for the count, the amount and the ITBIS; the other
/// figures of it (the selective consumption tax, the other taxes and the tip)
/// are not in the domain yet and the accountant enters them in the Office
/// Virtual.
/// </summary>
public record Sales607ConsumptionSummaryDto(int Count, decimal TotalAmount, decimal ItbisInvoiced);
