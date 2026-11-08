using Volterp.Application.DTOs.AccountingReportDtos;

namespace Volterp.Application.Interfaces;

/// <summary>The read side of the ledger: what moved, per account, over a period.</summary>
public interface IAccountingReportRepository
{
    Task<IReadOnlyList<AccountMovement>> GetAccountMovementsAsync(Guid companyId, DateOnly from, DateOnly to,
        CancellationToken ct = default);

    /// <summary>The movement of the income and expense accounts, without the closing entries.</summary>
    Task<IReadOnlyList<AccountMovement>> GetIncomeMovementsAsync(Guid companyId, DateOnly from, DateOnly to,
        CancellationToken ct = default);
}
