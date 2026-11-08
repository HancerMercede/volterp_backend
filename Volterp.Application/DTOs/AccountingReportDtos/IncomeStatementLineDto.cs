using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountingReportDtos;

/// <summary>A line of the income statement: the amount of an income or expense account, signed on its natural side.</summary>
public record IncomeStatementLineDto(
    Guid AccountId,
    string Code,
    string Name,
    AccountType AccountType,
    decimal Amount);
