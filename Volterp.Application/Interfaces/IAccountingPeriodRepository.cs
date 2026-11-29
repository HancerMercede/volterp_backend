using Volterp.Application.Helpers;
using Volterp.Domain.Entities;

namespace Volterp.Application.Interfaces;

public interface IAccountingPeriodRepository
{
    Task<PagedResult<AccountingPeriod>> GetAllPeriodsAsync(Guid companyId, int pageNumber, int pageSize,
        CancellationToken ct = default);

    /// <summary>The period arrives tracked: the closing and the reopening change it.</summary>
    Task<AccountingPeriod?> GetPeriodByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>The period of a company that covers exactly this window.</summary>
    Task<AccountingPeriod?> GetPeriodByRangeAsync(Guid companyId, DateOnly from, DateOnly to,
        CancellationToken ct = default);

    /// <summary>Whether a date falls inside a closed period of the company.</summary>
    Task<bool> IsDateInClosedPeriodAsync(Guid companyId, DateOnly date, CancellationToken ct = default);

    /// <summary>The periods of a company that share a day with this window.</summary>
    Task<IReadOnlyList<AccountingPeriod>> GetOverlappingPeriodsAsync(Guid companyId, DateOnly from, DateOnly to,
        CancellationToken ct = default);

    Task<AccountingPeriod> AddPeriodAsync(AccountingPeriod period, CancellationToken ct = default);
    Task UpdatePeriodAsync(AccountingPeriod period, CancellationToken ct = default);
}
