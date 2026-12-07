namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// The module the format asks for beside the file: the consumption invoices
/// that do not go in the detail, and the ones that are not there at all are
/// zero.
/// </summary>
public record Sales607ConsumptionSummaryDto(int Count, decimal TotalAmount);
