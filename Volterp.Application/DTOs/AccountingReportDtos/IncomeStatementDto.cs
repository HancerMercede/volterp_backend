namespace Volterp.Application.DTOs.AccountingReportDtos;

/// <summary>The income statement of a period: the income and expense accounts and the net result.</summary>
public record IncomeStatementDto(
    DateOnly From,
    DateOnly To,
    decimal TotalIncome,
    decimal TotalExpense,
    decimal NetResult,
    IReadOnlyList<IncomeStatementLineDto> Lines);
