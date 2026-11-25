using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountingReportDtos;

/// <summary>What moved on an account during the period: the aggregate and the account it belongs to.</summary>
public record AccountMovementDto(
    Guid AccountId,
    string Code,
    string Name,
    AccountType AccountType,
    decimal Debit,
    decimal Credit);
