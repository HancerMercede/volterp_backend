using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountingReportDtos;

/// <summary>The balance of an account in the period, signed on the natural side of the account.</summary>
public record AccountBalanceDto(
    Guid AccountId,
    string Code,
    string Name,
    AccountType AccountType,
    decimal Debit,
    decimal Credit,
    decimal Balance);
