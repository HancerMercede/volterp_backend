namespace Volterp.Application.DTOs.AccountingReportDtos;

/// <summary>The trial balance of a period: the movement of every account and the difference, which is zero.</summary>
public record BalanceDto(
    DateOnly From,
    DateOnly To,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal Difference,
    IReadOnlyList<AccountBalanceDto> Accounts);
