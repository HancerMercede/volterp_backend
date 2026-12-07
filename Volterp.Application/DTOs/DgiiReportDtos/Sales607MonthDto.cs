namespace Volterp.Application.DTOs.DgiiReportDtos;

/// <summary>
/// A month of the format 607: the rows of the detail and the summary of the
/// consumption that does not go in them.
/// </summary>
public record Sales607MonthDto(
    IReadOnlyList<Sales607RowDto> Rows,
    Sales607ConsumptionSummaryDto Consumption);
