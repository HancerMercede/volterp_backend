using Microsoft.EntityFrameworkCore;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class AccountingPeriodRepository(VolterpDbContext context) :
    RepositoryBase<AccountingPeriod>(context),
    IAccountingPeriodRepository
{
    public async Task<PagedResult<AccountingPeriod>> GetAllPeriodsAsync(Guid companyId, int pageNumber, int pageSize,
        CancellationToken ct = default)
        => await GetAllAsync(p => p.CompanyId == companyId, pageNumber, pageSize, ct);

    /// <summary>The period arrives tracked: the closing and the reopening change it.</summary>
    public async Task<AccountingPeriod?> GetPeriodByIdAsync(Guid id, CancellationToken ct = default)
        => await context.AccountingPeriods.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<AccountingPeriod?> GetPeriodByRangeAsync(Guid companyId, DateOnly from, DateOnly to,
        CancellationToken ct = default)
        => await context.AccountingPeriods
            .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.From == from && p.To == to, ct);

    public async Task<bool> IsDateInClosedPeriodAsync(Guid companyId, DateOnly date, CancellationToken ct = default)
        => await context.AccountingPeriods.AnyAsync(
            p => p.CompanyId == companyId
                 && p.Status == AccountingPeriodStatus.Closed
                 && p.From <= date
                 && p.To >= date, ct);

    /// <summary>The periods of a company that share a day with this window.</summary>
    public async Task<IReadOnlyList<AccountingPeriod>> GetOverlappingPeriodsAsync(Guid companyId, DateOnly from,
        DateOnly to, CancellationToken ct = default)
        => await context.AccountingPeriods
            .Where(p => p.CompanyId == companyId && p.From <= to && from <= p.To)
            .ToListAsync(ct);

    public async Task<AccountingPeriod> AddPeriodAsync(AccountingPeriod period, CancellationToken ct = default)
    {
        await AddAsync(period, ct);
        return period;
    }

    public Task UpdatePeriodAsync(AccountingPeriod period, CancellationToken ct = default)
    {
        context.Entry(period).State = EntityState.Modified;
        return Task.CompletedTask;
    }
}
